# Builds the native exe into dist\. Needs the .NET 10 SDK and the Visual Studio C++ build tools.
$root = Split-Path $PSScriptRoot
$env:PATH += ";${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"    # the linker step needs vswhere.exe
dotnet publish "$root\src" -c Release -o "$root\dist"
if ($LASTEXITCODE) { exit $LASTEXITCODE }
Remove-Item "$root\dist\*.pdb"                                              # debug symbols, not needed to run
