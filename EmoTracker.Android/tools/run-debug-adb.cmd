dotnet build "%~dp0..\EmoTracker.Android.csproj" -f net10.0-android -t:Run
adb logcat -s DOTNET mono-rt AndroidRuntime
pause