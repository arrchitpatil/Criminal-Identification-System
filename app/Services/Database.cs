using System.Data.Common;
using CriminalId.App.Models;
using MySqlConnector;

namespace CriminalId.App.Services;

/// <summary>All SQL is parameterised. One short-lived connection per call (MySqlConnector pools them).</summary>
public sealed class Database
{
    private readonly string _cs;
    public Database(string connectionString) { _cs = connectionString; }

    private async Task<MySqlConnection> OpenAsync()
    {
        var c = new MySqlConnection(_cs);
        await c.OpenAsync();
        return c;
    }

    private static object N(object v) => v ?? DBNull.Value;
    private static string S(DbDataReader r, string col) { int i = r.GetOrdinal(col); return r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i)); }
    private static int? I(DbDataReader r, string col) { int i = r.GetOrdinal(col); return r.IsDBNull(i) ? null : Convert.ToInt32(r.GetValue(i)); }
    private static DateTime? D(DbDataReader r, string col) { int i = r.GetOrdinal(col); return r.IsDBNull(i) ? null : Convert.ToDateTime(r.GetValue(i)); }

    public async Task<string> TestAsync()
    {
        try { await using var c = await OpenAsync(); return null; }
        catch (Exception ex) { return ex.Message; }
    }

    // ------------------------------------------------------------------ users
    public async Task<UserInfo> AuthenticateAsync(string username, string password)
    {
        await using var c = await OpenAsync();
        string hash; string role; int id; bool active;
        await using (var cmd = new MySqlCommand("SELECT id, password_hash, role, is_active FROM users WHERE username=@u", c))
        {
            cmd.Parameters.AddWithValue("@u", username);
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) { PasswordHasher.BurnTime(); return null; }
            id = Convert.ToInt32(r.GetValue(0));
            hash = r.GetString(1);
            role = r.GetString(2);
            active = Convert.ToInt32(r.GetValue(3)) != 0;
        }
        if (!active || !PasswordHasher.Verify(password, hash)) return null;

        await using (var up = new MySqlCommand("UPDATE users SET last_login=NOW() WHERE id=@i", c))
        {
            up.Parameters.AddWithValue("@i", id);
            await up.ExecuteNonQueryAsync();
        }
        return new UserInfo { Id = id, Username = username, Role = role };
    }

    public async Task AuditAsync(string user, string action, string detail = null)
    {
        try
        {
            await using var c = await OpenAsync();
            await using var cmd = new MySqlCommand("INSERT INTO audit_log(username, action, detail) VALUES (@u,@a,@d)", c);
            cmd.Parameters.AddWithValue("@u", user);
            cmd.Parameters.AddWithValue("@a", action);
            cmd.Parameters.AddWithValue("@d", N(detail));
            await cmd.ExecuteNonQueryAsync();
        }
        catch { /* auditing must never break the UI */ }
    }

    // ------------------------------------------------------------------ criminals
    private const string CriminalSelect =
        "SELECT c.*, (SELECT COUNT(*) FROM face_encodings f WHERE f.criminal_id = c.id) AS enc_count FROM criminals c ";

    private static Criminal ReadCriminal(DbDataReader r) => new Criminal
    {
        Id = Convert.ToInt32(r["id"]), CaseNo = S(r, "case_no"), FullName = S(r, "full_name"), Alias = S(r, "alias"),
        Gender = S(r, "gender"), Dob = D(r, "dob"), HeightCm = I(r, "height_cm"), Address = S(r, "address"),
        City = S(r, "city"), State = S(r, "state"), Status = S(r, "status"), RiskLevel = S(r, "risk_level"),
        Notes = S(r, "notes"), PhotoPath = S(r, "photo_path"), FaceCount = I(r, "enc_count") ?? 0
    };

    private static string Like(string s) =>
        "%" + (s ?? "").Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    public async Task<List<Criminal>> SearchAsync(string text, string status)
    {
        var list = new List<Criminal>();
        await using var c = await OpenAsync();
        await using var cmd = new MySqlCommand(CriminalSelect +
            "WHERE (@q = '' OR c.full_name LIKE @like OR c.case_no LIKE @like OR c.alias LIKE @like OR c.city LIKE @like) " +
            "AND (@s = '' OR c.status = @s) ORDER BY c.updated_at DESC LIMIT 500", c);
        cmd.Parameters.AddWithValue("@q", (text ?? "").Trim());
        cmd.Parameters.AddWithValue("@like", Like((text ?? "").Trim()));
        cmd.Parameters.AddWithValue("@s", status ?? "");
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(ReadCriminal(r));
        return list;
    }

    public async Task<Criminal> GetCriminalAsync(int id)
    {
        await using var c = await OpenAsync();
        await using var cmd = new MySqlCommand(CriminalSelect + "WHERE c.id=@i", c);
        cmd.Parameters.AddWithValue("@i", id);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? ReadCriminal(r) : null;
    }

    /// <summary>Insert (Id == 0) or update. Returns the record id.</summary>
    public async Task<int> SaveCriminalAsync(Criminal x)
    {
        await using var c = await OpenAsync();
        bool isNew = x.Id == 0;
        string sql = isNew
            ? "INSERT INTO criminals(case_no, full_name, alias, gender, dob, height_cm, address, city, state, status, risk_level, notes) " +
              "VALUES (@case,@name,@alias,@gender,@dob,@h,@addr,@city,@state,@status,@risk,@notes)"
            : "UPDATE criminals SET case_no=@case, full_name=@name, alias=@alias, gender=@gender, dob=@dob, height_cm=@h, address=@addr, " +
              "city=@city, state=@state, status=@status, risk_level=@risk, notes=@notes WHERE id=@id";
        await using var cmd = new MySqlCommand(sql, c);
        cmd.Parameters.AddWithValue("@case", x.CaseNo);
        cmd.Parameters.AddWithValue("@name", x.FullName);
        cmd.Parameters.AddWithValue("@alias", N(x.Alias));
        cmd.Parameters.AddWithValue("@gender", x.Gender);
        cmd.Parameters.AddWithValue("@dob", N(x.Dob));
        cmd.Parameters.AddWithValue("@h", N(x.HeightCm));
        cmd.Parameters.AddWithValue("@addr", N(x.Address));
        cmd.Parameters.AddWithValue("@city", N(x.City));
        cmd.Parameters.AddWithValue("@state", N(x.State));
        cmd.Parameters.AddWithValue("@status", x.Status);
        cmd.Parameters.AddWithValue("@risk", x.RiskLevel);
        cmd.Parameters.AddWithValue("@notes", N(x.Notes));
        if (!isNew) cmd.Parameters.AddWithValue("@id", x.Id);
        await cmd.ExecuteNonQueryAsync();
        return isNew ? (int)cmd.LastInsertedId : x.Id;
    }

    public async Task DeleteCriminalAsync(int id)
    {
        await using var c = await OpenAsync();
        await using var cmd = new MySqlCommand("DELETE FROM criminals WHERE id=@i", c);
        cmd.Parameters.AddWithValue("@i", id);
        await cmd.ExecuteNonQueryAsync();
    }

    // ------------------------------------------------------------------ crimes
    public async Task<List<CrimeRecord>> CrimesAsync(int criminalId)
    {
        var list = new List<CrimeRecord>();
        await using var c = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT id, criminal_id, fir_no, crime_type, description, city, state, occurred_on FROM crimes " +
            "WHERE criminal_id=@i ORDER BY occurred_on DESC, id DESC", c);
        cmd.Parameters.AddWithValue("@i", criminalId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            list.Add(new CrimeRecord
            {
                Id = Convert.ToInt32(r["id"]), CriminalId = criminalId, FirNo = S(r, "fir_no"), CrimeType = S(r, "crime_type"),
                Description = S(r, "description"), City = S(r, "city"), State = S(r, "state"), OccurredOn = D(r, "occurred_on")
            });
        return list;
    }

    public async Task AddCrimeAsync(CrimeRecord x)
    {
        await using var c = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "INSERT INTO crimes(criminal_id, fir_no, crime_type, description, city, state, occurred_on) " +
            "VALUES (@c,@fir,@t,@d,@city,@state,@on)", c);
        cmd.Parameters.AddWithValue("@c", x.CriminalId);
        cmd.Parameters.AddWithValue("@fir", N(x.FirNo));
        cmd.Parameters.AddWithValue("@t", x.CrimeType);
        cmd.Parameters.AddWithValue("@d", N(x.Description));
        cmd.Parameters.AddWithValue("@city", N(x.City));
        cmd.Parameters.AddWithValue("@state", N(x.State));
        cmd.Parameters.AddWithValue("@on", N(x.OccurredOn));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task DeleteCrimeAsync(int id)
    {
        await using var c = await OpenAsync();
        await using var cmd = new MySqlCommand("DELETE FROM crimes WHERE id=@i", c);
        cmd.Parameters.AddWithValue("@i", id);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<List<string>> CrimeTypesAsync()
    {
        var list = new List<string>();
        await using var c = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT crime_type FROM (SELECT crime_type FROM district_crime_stats UNION SELECT crime_type FROM crimes) t ORDER BY crime_type", c);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(r.GetString(0));
        return list;
    }

    // ------------------------------------------------------------------ dashboard
    private static async Task<int> Scalar(MySqlConnection c, string sql)
    {
        await using var cmd = new MySqlCommand(sql, c);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    public async Task<DashboardData> DashboardAsync()
    {
        var d = new DashboardData();
        await using var c = await OpenAsync();
        d.Total = await Scalar(c, "SELECT COUNT(*) FROM criminals");
        d.Wanted = await Scalar(c, "SELECT COUNT(*) FROM criminals WHERE status='Wanted'");
        d.InCustody = await Scalar(c, "SELECT COUNT(*) FROM criminals WHERE status='In Custody'");
        d.Faces = await Scalar(c, "SELECT COUNT(DISTINCT criminal_id) FROM face_encodings");
        d.Sightings7 = await Scalar(c, "SELECT COUNT(*) FROM sightings WHERE seen_at >= (NOW() - INTERVAL 7 DAY)");

        await using (var cmd = new MySqlCommand(
            "SELECT s.seen_at, c.full_name, c.case_no, s.similarity, s.source FROM sightings s " +
            "LEFT JOIN criminals c ON c.id = s.criminal_id ORDER BY s.seen_at DESC LIMIT 8", c))
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync())
                d.Recent.Add(new SightingRow
                {
                    SeenAt = Convert.ToDateTime(r["seen_at"]), Name = S(r, "full_name") ?? "(deleted)", CaseNo = S(r, "case_no"),
                    Similarity = Convert.ToDouble(r["similarity"]), Source = S(r, "source")
                });

        await using (var cmd = new MySqlCommand(CriminalSelect + "ORDER BY c.created_at DESC LIMIT 8", c))
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync()) d.Latest.Add(ReadCriminal(r));
        return d;
    }
}
