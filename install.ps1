<#
.SYNOPSIS
    Builds HTML Presenter and installs it for the current user (no administrator rights needed).

.DESCRIPTION
    Publishes the app to %LOCALAPPDATA%\Programs\HtmlPresenter, adds "HTML Presenter" to the Start menu
    and to the "Open with" menu of .html/.htm files. It does not change the default app for HTML files.
    To remove it, run uninstall.ps1 (-Uninstall here does the same).
#>
[CmdletBinding()]
param([switch]$Uninstall)

$ErrorActionPreference = 'Stop'
if ($Uninstall) {
    & (Join-Path $PSScriptRoot 'uninstall.ps1')
    return
}

$target = Join-Path $env:LOCALAPPDATA 'Programs\HtmlPresenter'
$exe = Join-Path $target 'HtmlPresenter.exe'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'HTML Presenter.lnk'
$progId = 'HtmlPresenter.Deck'
$classes = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\Classes')

function Update-ShellAssociations {
    Add-Type -Namespace HtmlPresenterSetup -Name Shell -MemberDefinition @'
[DllImport("shell32.dll")] public static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
'@
    [HtmlPresenterSetup.Shell]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)
}

if (Test-Path -LiteralPath $target) { Remove-Item -Path (Join-Path $target '*') -Recurse -Force }
dotnet publish (Join-Path $PSScriptRoot 'src\HtmlPresenter\HtmlPresenter.csproj') -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none `
    -p:PublishReferencesDocumentationFiles=false -o $target
if ($LASTEXITCODE) { throw "dotnet publish failed (exit code $LASTEXITCODE). Is HTML Presenter still running?" }

# CreateSubKey opens existing keys without touching their other values (other browsers stay in Open with).
$command = "`"$exe`" `"%1`""
$deck = $classes.CreateSubKey($progId)
$deck.SetValue('', 'HTML presentation')
$deck.CreateSubKey('DefaultIcon').SetValue('', "`"$exe`",0")
$deck.CreateSubKey('shell\open').SetValue('', 'Present with HTML Presenter')
$deck.CreateSubKey('shell\open\command').SetValue('', $command)
$application = $classes.CreateSubKey('Applications\HtmlPresenter.exe')
$application.SetValue('FriendlyAppName', 'HTML Presenter')
$application.CreateSubKey('shell\open\command').SetValue('', $command)
foreach ($extension in '.html', '.htm') {
    $application.CreateSubKey('SupportedTypes').SetValue($extension, '')
    $classes.CreateSubKey("$extension\OpenWithProgids").SetValue($progId, '')
}
Update-ShellAssociations

$link = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
$link.TargetPath = $exe
$link.Description = 'Present an HTML deck: slides on one screen, editable speaker notes on another'
$link.Save()

Write-Host "Installed: $exe"
Write-Host 'Right-click an .html deck > Open with > HTML Presenter, or start "HTML Presenter" from the Start menu.'
