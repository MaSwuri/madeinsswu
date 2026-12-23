@echo off
rem Builds dist\server\server.exe (voice server) for the game.
rem Usage: double-click. Result: copy the whole "dist\server" folder next to the game exe.
setlocal
cd /d "%~dp0"
set "MODEL=sherpa-onnx-sense-voice-zh-en-ja-ko-yue-2024-07-17"
set "PY="

rem --- find a Python that has the server packages
if defined CONDA_PREFIX call :try "%CONDA_PREFIX%\python.exe"
if not defined PY call :try "%~dp0.venv\Scripts\python.exe"
if not defined PY call :try "%USERPROFILE%\anaconda3\envs\castingspell-server\python.exe"
if not defined PY call :try "%USERPROFILE%\miniconda3\envs\castingspell-server\python.exe"
if not defined PY (
  echo [ERROR] Python with the server packages was not found.
  echo         Activate the environment you use for the server, then run this file from that terminal.
  goto :fail
)
echo [1/5] Python: %PY%

rem --- Anaconda keeps some DLLs (ffi, sqlite3, openssl...) in Library\bin. Without them server.exe closes at once.
set "BASE="
set "EXTRA="
"%PY%" -c "import sys; print(sys.base_prefix)" > "%TEMP%\sswuri_pybase.txt"
set /p BASE=<"%TEMP%\sswuri_pybase.txt"
del "%TEMP%\sswuri_pybase.txt" >nul 2>&1
set "OLDPATH=%PATH%"
set "PATH=%BASE%;%BASE%\Library\bin;%PATH%"
for %%d in (ffi.dll ffi-8.dll sqlite3.dll libcrypto-3-x64.dll libssl-3-x64.dll liblzma.dll libbz2.dll bzip2.dll libexpat.dll) do call :dll %%d

if not exist "models\sensevoice\%MODEL%\model.int8.onnx" (
  echo [ERROR] Voice model not found: models\sensevoice\%MODEL%\model.int8.onnx
  goto :fail
)

"%PY%" -c "import PyInstaller" >nul 2>&1
if errorlevel 1 (
  echo [2/5] Installing PyInstaller...
  "%PY%" -m pip install pyinstaller
  if errorlevel 1 goto :fail
) else (
  echo [2/5] PyInstaller is ready.
)

echo [3/5] Building server.exe. This takes a few minutes...
"%PY%" -m PyInstaller --noconfirm --clean --onedir --console --name server ^
  --distpath dist --workpath build --specpath build ^
  --collect-all sherpa_onnx --collect-all librosa --collect-all koroman ^
  --hidden-import uvicorn.protocols.websockets.websockets_impl ^
  --exclude-module faster_whisper --exclude-module ctranslate2 --exclude-module vosk ^
  --exclude-module torch --exclude-module tkinter --exclude-module matplotlib ^
  %EXTRA% ^
  main.py
if errorlevel 1 goto :fail

echo [4/5] Copying the voice model...
set "DST=dist\server\models\sensevoice\%MODEL%"
if not exist "%DST%" mkdir "%DST%"
copy /y "models\sensevoice\%MODEL%\*" "%DST%\" >nul
if errorlevel 1 goto :fail
if not exist "%DST%\model.int8.onnx" goto :fail

echo [5/5] Checking that server.exe really starts...
rem Use a clean PATH so the check behaves like a PC without Python.
set "PATH=%SystemRoot%\System32;%SystemRoot%"
"dist\server\server.exe" --check
if errorlevel 1 (
  echo [ERROR] server.exe was built but could not start.
  goto :fail
)
set "PATH=%OLDPATH%"
del "dist\server\server.log" >nul 2>&1

echo.
echo DONE: %~dp0dist\server
echo Copy this "server" folder next to the game exe.
pause
exit /b 0

:try
if not exist "%~1" exit /b 0
"%~1" -c "import sherpa_onnx, librosa, fastapi, uvicorn, sqlalchemy, soundfile" >nul 2>&1
if not errorlevel 1 set "PY=%~1"
exit /b 0

:dll
if exist "%BASE%\Library\bin\%~1" set EXTRA=%EXTRA% --add-binary "%BASE%\Library\bin\%~1;."
exit /b 0

:fail
echo.
echo BUILD FAILED. See the messages above.
pause
exit /b 1
