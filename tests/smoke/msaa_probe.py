import json
import os
import subprocess


def msaa_names(window):
    command = r"""
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
Add-Type -AssemblyName Accessibility
Add-Type -ReferencedAssemblies Accessibility @'
using System;
using Accessibility;
using System.Runtime.InteropServices;
public static class DeskKitSettingsAccessibility {
  [DllImport("oleacc.dll")]
  private static extern int AccessibleObjectFromWindow(IntPtr window, uint obj,
    ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IAccessible accessible);
  public static string[] Names(IntPtr window) {
    Guid iid = typeof(IAccessible).GUID;
    IAccessible accessible;
    Marshal.ThrowExceptionForHR(AccessibleObjectFromWindow(window, unchecked((uint)-4), ref iid, out accessible));
    try {
      var names = new string[accessible.accChildCount + 1];
      for (int i = 0; i < names.Length; i++) names[i] = accessible.get_accName(i);
      return names;
    } finally { Marshal.ReleaseComObject(accessible); }
  }
}
'@
[DeskKitSettingsAccessibility]::Names([IntPtr][Int64]$env:DeskKitSettingsProbe) | ConvertTo-Json -Compress
"""
    probe = dict(os.environ, DeskKitSettingsProbe=str(window))
    with subprocess.Popen(["powershell.exe", "-NoProfile", "-Command", command], env=probe,
                          stdout=subprocess.PIPE, encoding="utf-8") as process:
        output, _ = process.communicate(timeout=10)
        assert process.returncode == 0
        return json.loads(output)
