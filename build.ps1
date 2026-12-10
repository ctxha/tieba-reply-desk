$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path -LiteralPath $compiler)) {
        $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    }
    $references = '/r:System.Net.Http.dll', '/r:System.Web.dll', '/r:System.Web.Extensions.dll',
                  '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:Microsoft.VisualBasic.dll',
                  '/r:System.IO.Compression.dll', '/r:System.Xml.Linq.dll'
    New-Item -ItemType Directory -Path dist -Force | Out-Null
    & $compiler /nologo /codepage:65001 /target:winexe /optimize+ '/out:dist\TiebaReplyDesk.exe' @references '/resource:assets\desk-template.xlsx,DeskTemplate.xlsx' '/win32manifest:src\desk.manifest' src\DeskCore.cs src\DeskReports.cs src\DeskTheme.cs src\DeskWindow.cs
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
} finally {
    Pop-Location
}
