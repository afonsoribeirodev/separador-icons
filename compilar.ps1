# Usa o compilador de C# que ja vem com o Windows. Nao e preciso instalar nada.
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = 'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Web.Extensions.dll',
        'System.Xaml.dll', 'Microsoft.CSharp.dll', 'Microsoft.VisualBasic.dll',
        'System.Runtime.dll', 'System.Runtime.InteropServices.WindowsRuntime.dll', 'System.Runtime.WindowsRuntime.dll', 'System.Threading.Tasks.dll',
        'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll' | ForEach-Object { "/r:$net\$_" }
$refs += 'Windows.Foundation', 'Windows.Media', 'Windows.Storage' | ForEach-Object { "/r:$env:WINDIR\System32\WinMetadata\$_.winmd" }
& "$net\csc.exe" /nologo /utf8output /codepage:65001 /target:winexe /optimize+ /platform:x64 "/win32icon:$PSScriptRoot\icone.ico" "/out:$PSScriptRoot\SeparadorIcons.exe" $refs "$PSScriptRoot\src\*.cs"
exit $LASTEXITCODE
