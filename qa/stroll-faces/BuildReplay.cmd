@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
"%FX%\csc.exe" /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:ReplayMaker.exe /r:"%FX%\WPF\WindowsBase.dll" /r:"%FX%\WPF\PresentationCore.dll" /r:"%FX%\WPF\PresentationFramework.dll" /r:"%FX%\System.Xaml.dll" /r:"%FX%\System.Web.Extensions.dll" ReplayMaker.cs
if errorlevel 1 (popd & exit /b 1)
ReplayMaker.exe
set "result=%ERRORLEVEL%"
popd
exit /b %result%
