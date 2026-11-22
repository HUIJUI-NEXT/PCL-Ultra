param(
    [string]$Root
)

$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }

function Read-Xaml([string]$RelativePath) {
    $Path = Join-Path $Root $RelativePath
    if (-not (Test-Path -LiteralPath $Path)) { throw "Missing XAML source: $Path" }
    $Document = [System.Xml.XmlDocument]::new()
    $Document.PreserveWhitespace = $true
    $Document.Load($Path)
    return $Document
}

function Assert-TrueRounding([System.Xml.XmlElement]$Element, [string]$Name) {
    if ($Element.GetAttribute('UseLayoutRounding') -ne 'True') {
        throw "$Name must enable UseLayoutRounding."
    }
    if ($Element.GetAttribute('SnapsToDevicePixels') -ne 'True') {
        throw "$Name must enable SnapsToDevicePixels."
    }
}

$XamlNamespace = 'http://schemas.microsoft.com/winfx/2006/xaml'
$PresentationNamespace = 'http://schemas.microsoft.com/winfx/2006/xaml/presentation'

$Main = Read-Xaml 'Plain Craft Launcher 2\FormMain.xaml'
$MainManager = [System.Xml.XmlNamespaceManager]::new($Main.NameTable)
$MainManager.AddNamespace('x', $XamlNamespace)
$MainManager.AddNamespace('p', $PresentationNamespace)
$PanForm = $Main.SelectSingleNode("//p:Grid[@x:Name='PanForm']", $MainManager)
if ($null -eq $PanForm) { throw 'FormMain.xaml is missing the PanForm Grid.' }
Assert-TrueRounding $PanForm 'PanForm'

foreach ($RelativePath in @('Plain Craft Launcher 2\Controls\MyIconTextButton.xaml', 'Plain Craft Launcher 2\Controls\MyRadioButton.xaml')) {
    $Document = Read-Xaml $RelativePath
    $Manager = [System.Xml.XmlNamespaceManager]::new($Document.NameTable)
    $Manager.AddNamespace('x', $XamlNamespace)
    $Manager.AddNamespace('p', $PresentationNamespace)
    $Label = $Document.SelectSingleNode("//p:TextBlock[@x:Name='LabText']", $Manager)
    if ($null -eq $Label) { throw "$RelativePath is missing its LabText TextBlock." }
    Assert-TrueRounding $Label "$RelativePath LabText"
}

Write-Output 'PASS: main surface and navigation labels enable layout rounding and pixel snapping.'
