-- Criminal Identification System - MySQL 8 schema
CREATE DATABASE IF NOT EXISTS criminal_id CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE criminal_id;

CREATE TABLE IF NOT EXISTS users (
  id            INT AUTO_INCREMENT PRIMARY KEY,
  username      VARCHAR(50)  NOT NULL UNIQUE,
  password_hash VARCHAR(255) NOT NULL,              -- pbkdf2$iterations$salt_b64$hash_b64
  role          ENUM('admin','officer','viewer') NOT NULL DEFAULT 'officer',
  is_active     TINYINT(1)   NOT NULL DEFAULT 1,
  created_at    DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  last_login    DATETIME     NULL
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS criminals (
  id          INT AUTO_INCREMENT PRIMARY KEY,
  case_no     VARCHAR(30)  NOT NULL UNIQUE,
  full_name   VARCHAR(120) NOT NULL,
  alias       VARCHAR(120) NULL,
  gender      ENUM('Male','Female','Other') NOT NULL DEFAULT 'Male',
  dob         DATE NULL,
  height_cm   SMALLINT NULL,
  address     VARCHAR(255) NULL,
  city        VARCHAR(80)  NULL,
  state       VARCHAR(80)  NULL,
  status      ENUM('Wanted','In Custody','Released','Under Investigation') NOT NULL DEFAULT 'Under Investigation',
  risk_level  ENUM('Low','Medium','High') NOT NULL DEFAULT 'Low',
  notes       TEXT NULL,
  photo_path  VARCHAR(255) NULL,
  created_at  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  INDEX idx_name (full_name), INDEX idx_city (city), INDEX idx_status (status)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS crimes (
  id           INT AUTO_INCREMENT PRIMARY KEY,
  criminal_id  INT NOT NULL,
  fir_no       VARCHAR(40) NULL,
  crime_type   VARCHAR(80) NOT NULL,
  description  TEXT NULL,
  city         VARCHAR(80) NULL,
  state        VARCHAR(80) NULL,
  occurred_on  DATE NULL,
  FOREIGN KEY (criminal_id) REFERENCES criminals(id) ON DELETE CASCADE,
  INDEX idx_type (crime_type)
) ENGINE=InnoDB;

-- one row per enrolled face photo; 128-d dlib descriptor stored as float32 (512 bytes)
CREATE TABLE IF NOT EXISTS face_encodings (
  id           INT AUTO_INCREMENT PRIMARY KEY,
  criminal_id  INT NOT NULL,
  encoding     BLOB NOT NULL,
  source_image VARCHAR(255) NULL,
  created_at   DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  FOREIGN KEY (criminal_id) REFERENCES criminals(id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS sightings (
  id            INT AUTO_INCREMENT PRIMARY KEY,
  criminal_id   INT NULL,
  source        VARCHAR(80) NOT NULL,               -- 'image:<file>' or 'camera:0'
  distance      FLOAT NOT NULL,
  similarity    FLOAT NOT NULL,                     -- 0..100
  snapshot_path VARCHAR(255) NULL,
  seen_at       DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  FOREIGN KEY (criminal_id) REFERENCES criminals(id) ON DELETE SET NULL,
  INDEX idx_seen (seen_at)
) ENGINE=InnoDB;

-- regional / district level statistics used by the analytics charts
CREATE TABLE IF NOT EXISTS district_crime_stats (
  id          INT AUTO_INCREMENT PRIMARY KEY,
  state       VARCHAR(80) NOT NULL,
  district    VARCHAR(80) NOT NULL,
  crime_type  VARCHAR(80) NOT NULL,
  cases       INT NOT NULL,
  lat         DECIMAL(8,4) NULL,
  lng         DECIMAL(8,4) NULL,
  UNIQUE KEY uq_stat (state, district, crime_type)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS audit_log (
  id         INT AUTO_INCREMENT PRIMARY KEY,
  username   VARCHAR(50) NOT NULL,
  action     VARCHAR(60) NOT NULL,
  detail     VARCHAR(255) NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
) ENGINE=InnoDB;
