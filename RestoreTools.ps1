$ErrorActionPreference = 'Stop'
function Restore-Archive($RelativePath, $Url, $Hash) {
    $path = Join-Path $PSScriptRoot "tools/$RelativePath"
    if (Test-Path -LiteralPath $path) {
        if ((Get-FileHash -LiteralPath $path).Hash -eq $Hash) { return }
        throw "Unexpected checksum for $path"
    }
    $temp = "$path.$([guid]::NewGuid()).tmp"
    try {
        Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $temp
        if ((Get-FileHash -LiteralPath $temp).Hash -ne $Hash) { throw "Checksum mismatch for $Url" }
        Move-Item -LiteralPath $temp -Destination $path
    } finally {
        if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
    }
}

Restore-Archive 'luna/LunaTranslator_x64.zip' `
    'https://raw.githubusercontent.com/morilove37/KoiPage/a6261a0fcdddbc50168306425326ed8f6ef6b8a0/src-tauri/resources/luna/LunaTranslator_x64.zip' `
    '1D8A2FD8EC0AADE868471E0976491D2E97888D38F14D909F0E7628B9442410A3'
Restore-Archive 'luna/LunaTranslator-source.zip' `
    'https://codeload.github.com/HIllya51/LunaTranslator/zip/5a11c55e2cc8c0095a77f9f2145eb01bd6cfc410' `
    'D8558207A31CEBAB9AB0D985698AD86A86E451B3E1C85A45ACECA5CF6B96AC06'
Restore-Archive 'locale/Locale-Emulator-Core-source.zip' `
    'https://codeload.github.com/xupefei/Locale-Emulator-Core/zip/ae7160dc5deb97947396abcd784f9b98b6ee38b3' `
    '80040EAB31970EC1381BFA57A2C00B507501487EFAC0220DBD3CD8FB37007941'
Restore-Archive 'magpie/Magpie-source.zip' `
    'https://codeload.github.com/Blinue/Magpie/zip/refs/tags/v0.12.1' `
    'FAACCBD2AF3C55F5A3121742696CD2A3132BB6F3AC85134F331D1AC1C2D65A3B'
