# Three plain dark windows for the pet to climb on.
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type 'using System; using System.Runtime.InteropServices; public static class Dark { [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s); }'
function Make($title, $x, $y, $w, $h, $text, $color) {
  $f = New-Object Windows.Forms.Form
  $f.Text = $title; $f.StartPosition = 'Manual'; $f.Bounds = New-Object Drawing.Rectangle $x, $y, $w, $h
  $f.BackColor = [Drawing.Color]::FromArgb(24, 26, 38); $f.ShowIcon = $false
  $l = New-Object Windows.Forms.Label; $l.Dock = 'Fill'; $l.Padding = New-Object Windows.Forms.Padding 16
  $l.Font = New-Object Drawing.Font 'Consolas', 11; $l.ForeColor = [Drawing.ColorTranslator]::FromHtml($color); $l.Text = $text
  $f.Controls.Add($l)
  $v = 1; [Dark]::DwmSetWindowAttribute($f.Handle, 20, [ref]$v, 4) | Out-Null
  $f.Show(); $f
}
$all = @(
  (Make 'notes.txt' 130 400 400 240 "TO DO`n`n[x] finish the report`n[x] answer the emails`n[ ] get back to work`n[ ] stop watching the robot" '#9fb4d8'),
  (Make 'main.py' 690 210 460 370 "def work():`n    while True:`n        focus()`n        if robot.is_fighting():`n            watch(robot)`n`n`nif __name__ == '__main__':`n    work()" '#8fd6c4'))
[Windows.Forms.Application]::Run($all[0])
