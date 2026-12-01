@echo off
rem Creates the EmoTracker Android release keystore at
rem   %USERPROFILE%\.android-keys\emotracker-release.jks
rem Run it once; every release must be signed with this key. keytool asks for
rem the password (typed twice; nothing is shown while typing).
rem Never commit the keystore or its password.

set "KEYDIR=%USERPROFILE%\.android-keys"
set "KEYSTORE=%KEYDIR%\emotracker-release.jks"

if exist "%KEYSTORE%" (
  echo %KEYSTORE% already exists. Not overwriting it.
  pause
  exit /b 1
)

if not exist "%KEYDIR%" mkdir "%KEYDIR%"

"%JAVA_HOME%\bin\keytool.exe" -genkeypair -v -keystore "%KEYSTORE%" -alias emotracker -keyalg RSA -keysize 4096 -validity 36500 -dname "CN=EmoTracker Android"

echo.
if exist "%KEYSTORE%" (
  echo Created %KEYSTORE%
  echo Back up this file and its password somewhere safe.
) else (
  echo The keystore was not created.
)
pause
