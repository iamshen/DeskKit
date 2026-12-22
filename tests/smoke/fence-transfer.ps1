param(
    [Parameter(Mandatory=$true)][string]$Exe
)
$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Windows Sandbox guest required.' }
$Exe = (Resolve-Path -LiteralPath $Exe).Path
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Threading;

public static class FenceTransferProbe {
    [DllImport("user32", CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr previous, string cls, string title);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out Rect bounds);
    [DllImport("user32")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32")] static extern bool GetCursorInfo(ref CursorInfo info);
    [DllImport("user32", CharSet=CharSet.Unicode)] static extern IntPtr LoadCursor(IntPtr instance, IntPtr resource);
    [DllImport("user32")] static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extra);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] public static extern bool PostMessage(IntPtr h, uint message, IntPtr key, IntPtr parameter);

    [StructLayout(LayoutKind.Sequential)] public struct Point {
        public int X, Y;
        public Point(int x, int y) { X=x; Y=y; }
    }
    [StructLayout(LayoutKind.Sequential)] public struct Rect {
        public int Left, Top, Right, Bottom;
        public int Width { get { return Right-Left; } }
        public int Height { get { return Bottom-Top; } }
        public override string ToString() { return Left+","+Top+" "+Width+"x"+Height; }
    }
    [StructLayout(LayoutKind.Sequential)] struct CursorInfo {
        public int Size, Flags;
        public IntPtr Handle;
        public Point ScreenPosition;
    }
    public static Rect Bounds(IntPtr h) {
        Rect result;
        if (!GetWindowRect(h, out result)) throw new InvalidOperationException("Cannot read window bounds");
        return result;
    }
    public static IntPtr Find(uint pid, string cls, string title) {
        IntPtr h=IntPtr.Zero;
        while ((h=FindWindowEx(IntPtr.Zero, h, cls, title))!=IntPtr.Zero) {
            uint owner;
            GetWindowThreadProcessId(h, out owner);
            if (owner==pid) return h;
        }
        return IntPtr.Zero;
    }
    public static Point At(IntPtr h, int xDip, int yDip) {
        Rect r=Bounds(h);
        double scale=GetDpiForWindow(h)/96.0;
        return new Point(r.Left+(int)Math.Round(xDip*scale), r.Top+(int)Math.Round(yDip*scale));
    }
    static void Move(Point p) {
        if (!SetCursorPos(p.X,p.Y)) throw new InvalidOperationException("Cannot move guest pointer");
    }
    public static void Hover(IntPtr h, Point p) {
        Move(p);
        Thread.Sleep(150);
        if (WindowFromPoint(p)!=h) throw new InvalidOperationException("Fence hit point is obscured: "+p.X+","+p.Y);
    }
    public static void ExpectCursor(IntPtr h, Point p, int id) {
        Hover(h,p);
        IntPtr expected=LoadCursor(IntPtr.Zero,new IntPtr(id));
        for (int i=0; i<20; i++) {
            CursorInfo actual=new CursorInfo();
            actual.Size=Marshal.SizeOf(typeof(CursorInfo));
            if (GetCursorInfo(ref actual) && actual.Handle==expected && (actual.Flags&1)!=0) return;
            Thread.Sleep(50);
        }
        throw new InvalidOperationException("Expected cursor resource "+id+" at "+p.X+","+p.Y);
    }
    public static void Drag(IntPtr source, Point start, Point end) {
        Hover(source,start);
        mouse_event(2,0,0,0,UIntPtr.Zero);
        try {
            Thread.Sleep(100);
            for (int i=1; i<=24; i++) {
                Move(new Point(start.X+(end.X-start.X)*i/24,start.Y+(end.Y-start.Y)*i/24));
                Thread.Sleep(35);
            }
            Thread.Sleep(350);
        } finally {
            mouse_event(4,0,0,0,UIntPtr.Zero);
        }
        Thread.Sleep(250);
    }
    public static void Activate(IntPtr h, Point p) {
        Hover(h,p);
        for (int i=0; i<2; i++) {
            mouse_event(2,0,0,0,UIntPtr.Zero);
            mouse_event(4,0,0,0,UIntPtr.Zero);
            Thread.Sleep(80);
        }
    }
}
"@

function Wait-For([scriptblock]$probe, [string]$failure) {
    $deadline=[DateTime]::UtcNow.AddSeconds(10)
    do {
        $value=& $probe
        if ($value) { return $value }
        if ($proc -and $proc.HasExited) { throw "Preview exited: $($proc.ExitCode)" }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    throw $failure
}
function Find-Fence([string]$title) {
    Wait-For {
        $h=[FenceTransferProbe]::Find($proc.Id,'DeskKit.DesktopFence',$title)
        if ($h -ne 0 -and [FenceTransferProbe]::IsWindowVisible($h) -and [FenceTransferProbe]::Bounds($h).Width -gt 1) { $h }
    } "Could not find fence $title"
}
function Read-Layout {
    try { Get-Content -LiteralPath $layout -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop }
    catch { $null }
}
function Wait-Owner([string]$expected) {
    [void](Wait-For {
        $state=Read-Layout
        if ($null -eq $state) { return }
        $property=if ($state.item_owners) { $state.item_owners.PSObject.Properties[$item] }
        if ($expected) { $null -ne $property -and $property.Value -ceq $expected }
        else { $null -eq $property }
    } "Ownership did not become '$expected'")
}
function Assert-Item([string]$title, [bool]$visible) {
    if (Test-Path -LiteralPath $marker) { Remove-Item -LiteralPath $marker }
    $hwnd=Find-Fence $title
    [FenceTransferProbe]::Activate($hwnd,[FenceTransferProbe]::At($hwnd,40,90))
    if ($visible) {
        [void](Wait-For { Test-Path -LiteralPath $marker -PathType Leaf } "Item is missing from $title")
        Remove-Item -LiteralPath $marker
        Start-Sleep -Milliseconds 350
    } else {
        Start-Sleep -Milliseconds 700
        if (Test-Path -LiteralPath $marker) { throw "Unexpected item in $title" }
    }
}
function Start-Preview {
    $script:proc=Start-Process -FilePath $Exe -ArgumentList @('--preview-fences', ('"{0}"' -f $profile), ('"{0}"' -f $desktop)) -PassThru
    $script:tray=Wait-For {
        $h=[FenceTransferProbe]::Find($proc.Id,'DeskKit.Tray','DeskKit')
        if ($h -ne 0) { $h }
    } 'Preview tray not ready'
    [void](Find-Fence 'Desktop fixture')
    [void](Find-Fence 'Extra fixture')
    Start-Sleep -Milliseconds 300
}
function Stop-Preview {
    if (![FenceTransferProbe]::PostMessage($tray,0x111,[IntPtr]2,[IntPtr]::Zero) -or
        !$proc.WaitForExit(8000) -or $proc.ExitCode -ne 0) { throw 'Preview exit failed' }
    $proc.Dispose()
    $script:proc=$null
}
function Transfer-Item([string]$source,[string]$target,[string]$owner) {
    $src=Find-Fence $source
    $dst=Find-Fence $target
    $start=[FenceTransferProbe]::At($src,40,90)
    $end=[FenceTransferProbe]::At($dst,40,90)
    [FenceTransferProbe]::Hover($dst,$end)
    [FenceTransferProbe]::Drag($src,$start,$end)
    Wait-Owner $owner
    if ((Get-FileHash -LiteralPath $item).Hash -cne $hash -or @(Get-ChildItem -LiteralPath $desktop).Count -ne 1) {
        throw 'A virtual transfer changed fixture files'
    }
    Assert-Item $source $false
    Assert-Item $target $true
    "ole_transfer=$source -> $target persisted=True source_empty=True target_present=True file_unchanged=True"
}

$tempRoot=Join-Path $env:LOCALAPPDATA 'Temp'
$box=New-Item -ItemType Directory -Path (Join-Path $tempRoot ('DeskKit-transfer-'+[Guid]::NewGuid().ToString('N')))
$profile=$box.CreateSubdirectory('profile').FullName
$desktop=$box.CreateSubdirectory('desktop').FullName
$layout=Join-Path $profile 'layout.json'
$item=Join-Path $desktop 'transfer-probe.cmd'
$marker=Join-Path $box.FullName 'activated.txt'
$proc=$null
$oldDpi=[FenceTransferProbe]::SetThreadDpiAwarenessContext([IntPtr](-4))
try {
    [IO.File]::WriteAllText($item,"@echo activated>`"%~dp0..\activated.txt`"`r`n",[Text.Encoding]::ASCII)
    $hash=(Get-FileHash -LiteralPath $item).Hash
    $screen=[Windows.Forms.Screen]::PrimaryScreen
    # The two fixtures are far enough apart for all eight outward resize gestures.
    $first=@{id='desktop';title='Desktop fixture';rect=@{x=96;y=96;width=216;height=216};tabs=@(@{tab_id='desktop-tab';name='Desktop';target_path='desktop://desktop';is_mapped_folder=$false})}
    $second=@{id='extra';title='Extra fixture';rect=@{x=480;y=96;width=216;height=216};tabs=@(@{tab_id='extra-tab';name='Extra';target_path='desktop://extra';is_mapped_folder=$false})}
    @{version=2;theme=@{mode='light';global_opacity=1;icon_size=32};displays=@(@{device_id=$screen.DeviceName;resolution=@{width=$screen.Bounds.Width;height=$screen.Bounds.Height};fences=@($first,$second)})} |
        ConvertTo-Json -Depth 9 | Set-Content -LiteralPath $layout -Encoding ASCII
    Start-Preview
    Wait-Owner ''
    Assert-Item 'Desktop fixture' $true
    Assert-Item 'Extra fixture' $false
    'initial_desktop_item=True initial_regular_fence_empty=True'
    Transfer-Item 'Desktop fixture' 'Extra fixture' 'extra-tab'
    Stop-Preview
    Start-Preview
    Wait-Owner 'extra-tab'
    Assert-Item 'Desktop fixture' $false
    Assert-Item 'Extra fixture' $true
    'restart_preserved_item_owner=True'
    Transfer-Item 'Extra fixture' 'Desktop fixture' ''

    foreach ($direction in 'N','NE','E','SE','S','SW','W','NW') {
        $window=Find-Fence 'Desktop fixture'
        $before=[FenceTransferProbe]::Bounds($window)
        $scale=[FenceTransferProbe]::GetDpiForWindow($window)/96.0
        $delta=[int](16*$scale)
        $inset=[int](6*$scale) # Inside the 8 DIP band and clear of transparent rounded corners.
        $west=$direction.Contains('W'); $east=$direction.Contains('E')
        $north=$direction.Contains('N'); $south=$direction.Contains('S')
        $x=if ($west) { $before.Left+$inset } elseif ($east) { $before.Right-$inset-1 } else { [int](($before.Left+$before.Right)/2) }
        $y=if ($north) { $before.Top+$inset } elseif ($south) { $before.Bottom-$inset-1 } else { [int](($before.Top+$before.Bottom)/2) }
        $cursor=switch ($direction) {
            {$_ -in 'N','S'} { 32645 } # IDC_SIZENS
            {$_ -in 'E','W'} { 32644 } # IDC_SIZEWE
            {$_ -in 'NW','SE'} { 32642 } # IDC_SIZENWSE
            {$_ -in 'NE','SW'} { 32643 } # IDC_SIZENESW
        }
        $start=[FenceTransferProbe+Point]::new($x,$y)
        [FenceTransferProbe]::ExpectCursor($window,$start,$cursor)
        $dx=if ($west) { -$delta } elseif ($east) { $delta } else { 0 }
        $dy=if ($north) { -$delta } elseif ($south) { $delta } else { 0 }
        [FenceTransferProbe]::Drag($window,$start,[FenceTransferProbe+Point]::new(($x+$dx),($y+$dy)))
        $newWindow=Find-Fence 'Desktop fixture'
        $after=[FenceTransferProbe]::Bounds($newWindow)
        if (($west -and $after.Left -ge $before.Left) -or (!$west -and $after.Left -ne $before.Left) -or
            ($east -and $after.Right -le $before.Right) -or (!$east -and $after.Right -ne $before.Right) -or
            ($north -and $after.Top -ge $before.Top) -or (!$north -and $after.Top -ne $before.Top) -or
            ($south -and $after.Bottom -le $before.Bottom) -or (!$south -and $after.Bottom -ne $before.Bottom)) {
            throw "Resize $direction affected the wrong edges: $before -> $after"
        }
        $saved=Wait-For {
            $state=Read-Layout
            if ($state) {
                $fence=$state.displays.fences | Where-Object { $_.id -eq 'desktop' } | Select-Object -First 1
                if ($fence -and [Math]::Abs($fence.rect.x*$scale+$screen.Bounds.X-$after.Left) -le 1 -and
                    [Math]::Abs($fence.rect.y*$scale+$screen.Bounds.Y-$after.Top) -le 1 -and
                    [Math]::Abs($fence.rect.width*$scale-$after.Width) -le 1 -and
                    [Math]::Abs($fence.rect.height*$scale-$after.Height) -le 1) { $fence }
            }
        } "Resize $direction was not saved"
        "resize=$direction cursor=$cursor bounds=$before -> $after saved=True"
    }
    $window=Find-Fence 'Desktop fixture'
    [FenceTransferProbe]::ExpectCursor($window,[FenceTransferProbe]::At($window,40,90),32512)
    'interior_cursor=arrow'
    # Exercise the actual New fence tray command while a desktop item exists.
    if (![FenceTransferProbe]::PostMessage($tray,0x111,[IntPtr]3,[IntPtr]::Zero)) { throw 'New fence command failed' }
    $created=Wait-For {
        $state=Read-Layout
        if ($state) {
            $rows=@($state.displays.fences | Where-Object { $_.id -notin @('desktop','extra') })
            if ($rows.Count -eq 1) { $rows[0] }
        }
    } 'New fence was not persisted'
    if ($created.tabs.Count -ne 1 -or $created.tabs[0].is_mapped_folder -or $created.tabs[0].target_path -ne "desktop://manual/$($created.id)") {
        throw 'New fence is not a regular desktop fence'
    }
    Assert-Item $created.title $false
    Assert-Item 'Desktop fixture' $true
    'new_regular_fence_empty=True desktop_item_preserved=True'
    Stop-Preview
    'PASS: virtual ownership, restart, physical mouse OLE, all eight resize directions and cursors'
} finally {
    if ($null -ne $proc) {
        if (!$proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
        $proc.Dispose()
    }
    [void][FenceTransferProbe]::SetThreadDpiAwarenessContext($oldDpi)
    $temp=[IO.Path]::GetFullPath($tempRoot).TrimEnd([IO.Path]::DirectorySeparatorChar)
    if ($box.Parent.FullName -eq $temp -and $box.Name -like 'DeskKit-transfer-*') { $box.Delete($true) }
}
