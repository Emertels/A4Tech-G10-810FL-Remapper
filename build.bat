@echo off
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /win32icon:"%~dp0app.ico" /out:"%~dp0A4TechG10Remapper.exe" "%~dp0A4TechG10Remapper.cs"
if %errorlevel% neq 0 (
    echo Falha ao compilar.
    pause
    exit /b %errorlevel%
)
echo Compilado com sucesso: %~dp0A4TechG10Remapper.exe
