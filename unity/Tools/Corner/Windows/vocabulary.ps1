# Reuse the Cocoa host's ordered vocabulary without shipping the source.
$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw -Encoding UTF8 ../Questions.h
function table($name, $prefix, $count) {
    $pattern = [regex]::Escape($prefix) + '\s*@\[(.*?)\]'
    $match = [regex]::Match($source, $pattern, 'Singleline')
    $values = [regex]::Matches($match.Groups[1].Value, '@("[^"]*")')
    if ($values.Count -ne $count) { throw "Check $name against Questions.h" }
    "static const Words $name = {" + (($values | ForEach-Object { $_.Groups[1].Value }) -join ',') + '};'
}
@(
    table topics 'return' 40
    table english 'english =' 11
    table filipino 'filipino =' 11
    table named 'named =' 4
    table lowForms 'lowForms =' 20
    table signals 'signals =' 62
) | Set-Content -Encoding UTF8 vocabulary.inc
