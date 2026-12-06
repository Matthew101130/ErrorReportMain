param(
    [Parameter(Mandatory = $true)]
    [string]$LauncherPath
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()

$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $LauncherPath).Path)
$editorType = $assembly.GetType('ErrorReportLauncher.PopupEditorForm', $true)
$private = [Reflection.BindingFlags]'Instance,NonPublic'
$createControls = [Windows.Forms.Control].GetMethod('CreateControl', $private, $null, [type[]]@([bool]), $null)
$validate = [Func[string,string]] { param($name) return $null }

function Get-EditorField($Editor, [string]$Name) {
    ,($editorType.GetField($Name, $private).GetValue($Editor))
}

foreach ($cppMode in @($false, $true)) {
    $editor = if ($cppMode) {
        [Activator]::CreateInstance($editorType, $private, $null, [object[]]@($null, $false, $validate, 'demo'), $null)
    } else {
        [Activator]::CreateInstance($editorType, [object[]]@($null, $false))
    }
    try {
        $null = $createControls.Invoke($editor, @($true))
        $null = $editorType.GetMethod('OnLoad', $private).Invoke($editor, @([EventArgs]::Empty))
        $selector = Get-EditorField $editor '_functionCombo'
        $table = Get-EditorField $editor '_paramsTable'
        $caption = $table.GetControlFromPosition(0, 0)
        $callName = Get-EditorField $editor '_callName'
        $callNameField = $callName.Parent
        $content = Get-EditorField $editor '_content'
        $preview = Get-EditorField $editor '_preview'
        $viewport = Get-EditorField $editor '_viewport'
        $footer = Get-EditorField $editor '_footer'
        $expectedRows = @(3, 5, 5, 8, 6)
        $customTitle = Get-EditorField $editor '_customTitle'

        foreach ($index in @(3, 0, 4, 2, 1, 3, 0, 3)) {
            $selector.SelectedIndex = $index
            [Windows.Forms.Application]::DoEvents()
            if ($table.GetControlFromPosition(0, 0) -ne $caption -or $selector.Parent -ne $table) {
                throw 'Switching popup types rebuilt the selector row.'
            }
            if ($cppMode -and ($callName.Parent -ne $callNameField -or $callName.Text -cne 'demo')) {
                throw 'Switching popup types disturbed the call name field.'
            }
            $rows = $expectedRows[$index] + [int]$cppMode
            if ($table.RowCount -ne $rows -or $table.Controls.Count -ne 2 * $rows) {
                throw "Unexpected parameter rows for popup type $index."
            }
            if ($preview.Parent.Top -lt $content.GetControlFromPosition(0, 0).Bottom -or $viewport.Bottom -gt $footer.Top) {
                throw 'The settings, preview and footer overlap.'
            }
            if ($index -eq 3) { $customTitle.Text = 'Preview redraw test' }
        }

        $selector.SelectedIndex = 0
        $selector.SelectedIndex = 3
        [Windows.Forms.Application]::DoEvents()
        if ($customTitle.Text -cne 'Preview redraw test' -or $preview.Data.Title -cne $customTitle.Text) {
            throw 'The preview lost the custom title after switching types.'
        }
    } finally {
        $editor.Dispose()
    }
}

Write-Output 'Popup editor type changes preserve the selector, call name, settings and preview layout in both modes.'
