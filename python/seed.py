"""Fictional demo records so the app has something to show. No real people; no photos (enroll faces yourself)."""
RECORDS = [
 ("DEMO-0001","Vikram Rao Patil","Vicky","Male","1988-03-14",176,"Pune","Maharashtra","Wanted","High",[("Robbery","Pune","2025-01-18"),("Burglary","Pune","2024-09-02")]),
 ("DEMO-0002","Sanjay Kulkarni",None,"Male","1979-11-02",168,"Nashik","Maharashtra","In Custody","Medium",[("Cheating","Nashik","2024-06-21"),("Counterfeiting","Nashik","2024-07-30")]),
 ("DEMO-0003","Imran Qureshi","Imu","Male","1992-07-25",181,"Mumbai","Maharashtra","Wanted","High",[("Auto Theft","Mumbai","2025-02-11"),("Theft","Thane","2025-03-04"),("Robbery","Mumbai","2025-03-29")]),
 ("DEMO-0004","Prakash More",None,"Male","1985-01-09",172,"Nagpur","Maharashtra","Released","Low",[("Riots","Nagpur","2023-12-12")]),
 ("DEMO-0005","Anita Shinde","Annu","Female","1990-05-30",160,"Aurangabad","Maharashtra","Under Investigation","Medium",[("Cheating","Aurangabad","2025-04-17")]),
 ("DEMO-0006","Rahul Jadhav",None,"Male","1995-09-18",178,"Kolhapur","Maharashtra","In Custody","High",[("Attempt To Murder","Kolhapur","2024-11-05"),("Riots","Kolhapur","2024-11-05")]),
 ("DEMO-0007","Deepak Gaikwad","DG","Male","1983-12-27",170,"Solapur","Maharashtra","Wanted","Medium",[("Dacoity","Solapur","2025-05-08"),("Burglary","Solapur","2025-01-30")]),
 ("DEMO-0008","Mohan Pawar",None,"Male","1976-08-03",165,"Thane","Maharashtra","Released","Low",[("Theft","Thane","2022-10-14")]),
 ("DEMO-0009","Neha Bhosale",None,"Female","1993-02-21",158,"Pune","Maharashtra","Under Investigation","Low",[("Counterfeiting","Pune","2025-06-02")]),
 ("DEMO-0010","Sameer Naik","Sam","Male","1989-06-11",174,"Mumbai","Maharashtra","Wanted","High",[("Murder","Mumbai","2025-02-26"),("Robbery","Mumbai","2024-12-19")]),
 ("DEMO-0011","Ganesh Thorat",None,"Male","1991-10-08",169,"Nagpur","Maharashtra","In Custody","Medium",[("Auto Theft","Nagpur","2024-08-23"),("Auto Theft","Nagpur","2024-10-01")]),
 ("DEMO-0012","Farah Sheikh",None,"Female","1987-04-16",163,"Nashik","Maharashtra","Released","Low",[("Cheating","Nashik","2023-05-19")]),
 ("DEMO-0013","Ajay Chavan","Ajju","Male","1994-01-29",180,"Kolhapur","Maharashtra","Wanted","High",[("Kidnapping & Abduction","Kolhapur","2025-03-15")]),
 ("DEMO-0014","Rohit Sawant",None,"Male","1986-09-05",173,"Aurangabad","Maharashtra","Under Investigation","Medium",[("Burglary","Aurangabad","2025-04-03"),("Theft","Aurangabad","2025-04-20")]),
]


def seed(db):
    """Inserts demo records; skips ones that already exist. Returns number of criminals added."""
    added = 0
    for (case, name, alias, gender, dob, h, city, state, status, risk, crimes) in RECORDS:
        if db.query("SELECT id FROM criminals WHERE case_no=%s", (case,)):
            continue
        cid = db.execute(
            "INSERT INTO criminals(case_no,full_name,alias,gender,dob,height_cm,city,state,status,risk_level,notes)"
            " VALUES (%s,%s,%s,%s,%s,%s,%s,%s,%s,%s,%s)",
            (case, name, alias, gender, dob, h, city, state, status, risk, "DEMO RECORD - fictional data for testing."))
        for i, (ctype, ccity, when) in enumerate(crimes, 1):
            db.execute("INSERT INTO crimes(criminal_id,fir_no,crime_type,description,city,state,occurred_on)"
                       " VALUES (%s,%s,%s,%s,%s,%s,%s)",
                       (cid, f"FIR/{when[:4]}/{cid:03d}{i}", ctype, f"{ctype} case (demo).", ccity, state, when))
        added += 1
    return added
