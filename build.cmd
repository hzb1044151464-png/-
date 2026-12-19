@echo off
cd /d "%~dp0"
set "f=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
"%f%\csc.exe" /nologo /codepage:65001 /lib:"%f%\WPF" /r:PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Security.dll,System.Device.dll,System.Web.Extensions.dll /target:winexe /optimize+ /win32icon:QingXu.ico /resource:QingXu.ico,QingXu.ico /out:QingXu.exe Desk.cs Desktop.cs WebIcons.cs Notes.cs ClipStore.cs ClipBridge.cs ClipView.cs Plans.cs Finish.cs Holidays.cs Weather.cs
