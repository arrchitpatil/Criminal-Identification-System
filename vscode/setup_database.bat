@echo off
setlocal
cd /d "%~dp0"
echo === MySQL setup (optional - only if you use MySQL instead of SQLite) ===
echo Edit database\create_user.sql first (strong password) and put the same one in config.ini under [database].
pause
where mysql >nul 2>nul || (echo mysql.exe not in PATH. Run database\schema.sql and database\create_user.sql in MySQL Workbench, then press a key. & pause & goto :py)
mysql -u root -p < database\schema.sql
mysql -u root -p < database\create_user.sql
:py
call .venv\Scripts\activate.bat
python python\face_cli.py init-db --seed
echo.
echo Create your administrator login:
set /p CISUSER=Username [admin]: 
if "%CISUSER%"=="" set CISUSER=admin
python python\face_cli.py create-user --username %CISUSER% --role admin
python python\face_cli.py health
pause
