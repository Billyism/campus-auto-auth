<#
  给 exe 写入 Win32 版本资源（RT_VERSION）
  ------------------------------------------------------------------
  背景：系统自带 csc.exe 只会写 .NET 程序集属性，不会生成 Win32 版本资源。
        资源管理器「属性-详细信息」和任务管理器「启动-发布者」读的是 Win32 版本资源，
        所以不补这一步，发布者/版权等字段就是空白。
  做法：用 UpdateResource API 直接写入 RT_VERSION（类型 16，名称 1）。
  ------------------------------------------------------------------
  用法：
    powershell -ExecutionPolicy Bypass -File add-versioninfo.ps1 -ExePath .\RuijieAuth.exe
#>
param(
    [Parameter(Mandatory = $true)][string]$ExePath,
    [string]$Company    = 'anny',
    [string]$Product    = '校园网自动认证',
    [string]$Desc       = '校园网自动认证',
    [string]$Copyright  = '© 2026 anny',
    [string]$Version    = '1.5.1.0',
    [string]$OriginalName = 'RuijieAuth.exe'
)

Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Runtime.InteropServices;

public static class VerPatch
{
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern IntPtr BeginUpdateResource(string fileName, bool deleteExisting);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool UpdateResource(IntPtr h, IntPtr type, IntPtr name, ushort lang, byte[] data, uint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool EndUpdateResource(IntPtr h, bool discard);

    // 通用资源节点：wLength / wValueLength / wType + key + 对齐 + value + 对齐 + children
    static byte[] Node(string key, int type, int valueLen, byte[] value, byte[] children)
    {
        MemoryStream ms = new MemoryStream();
        BinaryWriter w = new BinaryWriter(ms);
        w.Write((ushort)0);
        w.Write((ushort)valueLen);
        w.Write((ushort)type);
        foreach (char c in key) { w.Write((byte)(c & 0xFF)); w.Write((byte)(c >> 8)); }
        w.Write((ushort)0);
        while (ms.Position % 4 != 0) w.Write((byte)0);
        if (value != null) { w.Write(value); while (ms.Position % 4 != 0) w.Write((byte)0); }
        if (children != null) w.Write(children);
        w.Flush();
        long len = ms.Length;
        ms.Position = 0;
        w.Write((ushort)len);
        w.Flush();
        return ms.ToArray();
    }

    static byte[] StrBytes(string s)
    {
        MemoryStream ms = new MemoryStream();
        BinaryWriter w = new BinaryWriter(ms);
        foreach (char c in s) { w.Write((byte)(c & 0xFF)); w.Write((byte)(c >> 8)); }
        w.Write((ushort)0);
        w.Flush();
        return ms.ToArray();
    }

    static byte[] StringNode(string key, string value)
    {
        return Node(key, 1, value.Length + 1, StrBytes(value), null);
    }

    static byte[] FixedFileInfo(string version)
    {
        string[] p = version.Split('.');
        int a = int.Parse(p[0]);
        int b = p.Length > 1 ? int.Parse(p[1]) : 0;
        int c = p.Length > 2 ? int.Parse(p[2]) : 0;
        int d = p.Length > 3 ? int.Parse(p[3]) : 0;
        MemoryStream ms = new MemoryStream();
        BinaryWriter w = new BinaryWriter(ms);
        w.Write(0xFEEF04BDu);
        w.Write(0x00010000u);
        w.Write((uint)((a << 16) | b));
        w.Write((uint)((c << 16) | d));
        w.Write((uint)((a << 16) | b));
        w.Write((uint)((c << 16) | d));
        w.Write(0x3Fu);
        w.Write(0u);
        w.Write(0x40004u);
        w.Write(1u);
        w.Write(0u);
        w.Write(0u);
        w.Write(0u);
        w.Flush();
        return ms.ToArray();
    }

    public static void Apply(string path, string company, string product, string desc,
                             string copyright, string version, string originalName)
    {
        MemoryStream sb = new MemoryStream();
        byte[][] items = new byte[][] {
            StringNode("CompanyName", company),
            StringNode("FileDescription", desc),
            StringNode("FileVersion", version),
            StringNode("InternalName", "RuijieAuth"),
            StringNode("LegalCopyright", copyright),
            StringNode("OriginalFilename", originalName),
            StringNode("ProductName", product),
            StringNode("ProductVersion", version)
        };
        foreach (byte[] it in items) sb.Write(it, 0, it.Length);

        // 语言 0x0804（简体中文）/ 代码页 0x04B0（1200，UTF-16）
        byte[] stringTable = Node("080404b0", 1, 0, null, sb.ToArray());
        byte[] stringFileInfo = Node("StringFileInfo", 1, 0, null, stringTable);

        byte[] trans = new byte[] { 0x04, 0x08, 0xB0, 0x04 };
        byte[] transNode = Node("Translation", 0, trans.Length, trans, null);
        byte[] varFileInfo = Node("VarFileInfo", 1, 0, null, transNode);

        MemoryStream cb = new MemoryStream();
        cb.Write(stringFileInfo, 0, stringFileInfo.Length);
        cb.Write(varFileInfo, 0, varFileInfo.Length);

        byte[] fixedInfo = FixedFileInfo(version);
        byte[] root = Node("VS_VERSION_INFO", 0, fixedInfo.Length, fixedInfo, cb.ToArray());

        IntPtr h = BeginUpdateResource(path, false); // false = 保留已有图标等资源
        if (h == IntPtr.Zero) throw new Exception("BeginUpdateResource 失败，错误码 " + Marshal.GetLastWin32Error());

        bool ok = UpdateResource(h, (IntPtr)16, (IntPtr)1, 0x0804, root, (uint)root.Length);
        int err = ok ? 0 : Marshal.GetLastWin32Error();
        if (!EndUpdateResource(h, false)) throw new Exception("EndUpdateResource 失败");
        if (!ok) throw new Exception("UpdateResource 失败，错误码 " + err);
    }
}
'@

[VerPatch]::Apply((Resolve-Path $ExePath).Path, $Company, $Product, $Desc, $Copyright, $Version, $OriginalName)

$vi = (Get-Item $ExePath).VersionInfo
Write-Output ("VERSIONINFO: 公司={0} | 产品={1} | 说明={2} | 版本={3} | 版权={4}" -f `
    $vi.CompanyName, $vi.ProductName, $vi.FileDescription, $vi.FileVersion, $vi.LegalCopyright)
