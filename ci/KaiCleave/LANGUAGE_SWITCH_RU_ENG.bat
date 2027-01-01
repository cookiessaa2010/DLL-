@echo off
setlocal
pushd "%~dp0" || exit /b 1
choice /C 12 /N /M "1 - Russian (RU), 2 - English (ENG): "
set "pick=%errorlevel%"
set "lang="
if "%pick%"=="1" set "lang=RU"
if "%pick%"=="2" set "lang=ENG"
if not defined lang goto fail
set "tmpfile=LANGUAGE.%RANDOM%.%RANDOM%.tmp"
if exist "%tmpfile%" goto fail
(> "%tmpfile%" echo %lang%) || goto fail
move /y "%tmpfile%" "LANGUAGE.current.txt" >nul || goto fail
findstr /x /c:"%lang%" "LANGUAGE.current.txt" >nul || goto fail
echo Language set to %lang%. Restart Bannerlord.
popd
pause
exit /b 0
:fail
echo Language was not confirmed. Check access to LANGUAGE.current.txt.
popd
pause
exit /b 1
