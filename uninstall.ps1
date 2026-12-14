<#
.SYNOPSIS
    Removes HTML Presenter for the current user (no administrator rights needed).

.DESCRIPTION
    Removes the app from %LOCALAPPDATA%\Programs\HtmlPresenter, the Start menu shortcut and the
    "Open with" entries for .html/.htm files, including the ones Windows adds when you pick the app there.
    Your presentations and the notes saved inside them are not touched.
    Settings (screens, font size, split) and the WebView2 cache in %LOCALAPPDATA%\HtmlPresenter are kept,
    unless you add -RemoveSettings.

.EXAMPLE
    .\uninstall.ps1
.EXAMPLE
    .\uninstall.ps1 -RemoveSettings
#>
[CmdletBinding()]
param([switch]$RemoveSettings)

$ErrorActionPreference = 'Stop'
$target = Join-Path $env:LOCALAPPDATA 'Programs\HtmlPresenter'
$settings = Join-Path $env:LOCALAPPDATA 'HtmlPresenter'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'HTML Presenter.lnk'
$progId = 'HtmlPresenter.Deck'
$exeName = 'HtmlPresenter.exe'

$running = Get-Process -Name HtmlPresenter -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -and $_.Path.StartsWith($target, [StringComparison]::OrdinalIgnoreCase) }
if ($running) { throw 'HTML Presenter is running. Close it, then run the uninstaller again.' }

$classes = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\Classes', $true)
$classes.DeleteSubKeyTree($progId, $false)
$classes.DeleteSubKeyTree("Applications\$exeName", $false)
foreach ($extension in '.html', '.htm') {
    $openWith = $classes.OpenSubKey("$extension\OpenWithProgids", $true)
    if ($openWith) { $openWith.DeleteValue($progId, $false); $openWith.Dispose() }

    # Explorer's own "Open with" history for the extension.
    $fileExts = "Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\$extension"
    $progIds = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey("$fileExts\OpenWithProgids", $true)
    if ($progIds) {
        foreach ($name in @($progIds.GetValueNames() | Where-Object { $_ -in $progId, "Applications\$exeName" })) { $progIds.DeleteValue($name) }
        $progIds.Dispose()
    }
    $list = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey("$fileExts\OpenWithList", $true)
    if ($list) {
        $letters = @($list.GetValueNames() | Where-Object { $_.Length -eq 1 -and "$($list.GetValue($_))" -ieq $exeName })
        foreach ($letter in $letters) { $list.DeleteValue($letter) }
        $order = $list.GetValue('MRUList')
        if ($letters -and $order) { $list.SetValue('MRUList', (-join ($order.ToCharArray() | Where-Object { "$_" -notin $letters }))) }
        $list.Dispose()
    }
}
$classes.Dispose()

Remove-Item -LiteralPath $shortcut -ErrorAction SilentlyContinue
if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Recurse -Force }
if ($RemoveSettings -and (Test-Path -LiteralPath $settings)) { Remove-Item -LiteralPath $settings -Recurse -Force }

Add-Type -Namespace HtmlPresenterSetup -Name Shell -MemberDefinition @'
[DllImport("shell32.dll")] public static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
'@
[HtmlPresenterSetup.Shell]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)

Write-Host 'HTML Presenter removed.'
if ($RemoveSettings) { Write-Host 'Settings and the WebView2 cache were removed too.' }
else { Write-Host "Settings remain in $settings (run with -RemoveSettings to remove them)." }
Write-Host 'Your presentations and the notes saved inside them were not changed.'
