@echo off
setlocal
cd /d "%~dp0"
echo === Criminal Identification System: setup ===
echo   setup.bat          = SQLite (no database server needed)
echo   setup.bat mysql    = keep MySQL settings (then run setup_database.bat)
where python >nul 2>nul || (echo Python 3.10+ not found. Install it from python.org and tick "Add to PATH". & pause & exit /b 1)
if not exist .venv python -m venv .venv
call .venv\Scripts\activate.bat
python -m pip install --upgrade pip
pip install -r python\requirements.txt
pip install -r python\requirements-dlib.txt
if errorlevel 1 (
  echo dlib failed to build - trying the prebuilt wheel...
  pip install dlib-bin
)
if not exist config.ini (
  copy config.example.ini config.ini >nul
  if /i not "%1"=="mysql" python -c "import re;p='config.ini';s=open(p).read();open(p,'w').write(re.sub(r'(?m)^backend\s*=\s*mysql.*','backend  = sqlite',s))"
)
python python\download_models.py
if /i "%1"=="mysql" (
  echo Now edit config.ini and run setup_database.bat
  pause
  exit /b 0
)
python python\face_cli.py init-db --seed
echo.
echo Create your administrator login:
set /p CISUSER=Username [admin]: 
if "%CISUSER%"=="" set CISUSER=admin
python python\face_cli.py create-user --username %CISUSER% --role admin
python python\face_cli.py health
echo.
echo Done. Start the app with run_web.bat
pause
