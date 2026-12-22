param(
    [Parameter(Mandatory)][string]$Directory,
    [Parameter(Mandatory)][string]$FileVersion,
    [Parameter(Mandatory)][string]$ProductVersion
)
$ErrorActionPreference = 'Stop'
if ($FileVersion -notmatch '\A\d+\.\d+\.\d+\.\d+\z' -or
    $ProductVersion -notmatch '\A[0-9A-Za-z.+-]+\z') { throw 'Invalid native DLL version' }
$numbers = $FileVersion.Replace('.', ',')
@"
1 VERSIONINFO
FILEVERSION $numbers
PRODUCTVERSION $numbers
FILEOS 0x40004
FILETYPE 2
BEGIN
    BLOCK "StringFileInfo"
    BEGIN
        BLOCK "040904B0"
        BEGIN
            VALUE "ProductName", "DeskKit"
            VALUE "ProductVersion", "$ProductVersion"
            VALUE "FileVersion", "$FileVersion"
        END
    END
    BLOCK "VarFileInfo"
    BEGIN
        VALUE "Translation", 0x0409, 1200
    END
END
"@ | Set-Content -LiteralPath "$Directory/SigningVersion.rc" -Encoding ascii
