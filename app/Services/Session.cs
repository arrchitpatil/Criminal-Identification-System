using CriminalId.App.Models;

namespace CriminalId.App.Services;

public static class Session
{
    public static UserInfo User { get; private set; }
    public static Database Db { get; } = new Database(AppConfig.ConnectionString);
    public static void SignIn(UserInfo u) => User = u;
    public static void Clear() => User = null;
}
