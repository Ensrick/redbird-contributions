using System;
using System.Runtime.InteropServices;
using System.Text;

namespace RedBird.Extensions.InlineC;

internal sealed class Utf8String : IDisposable
{
    public Utf8String(string? value)
    {
        if (value is null) return;
        byte[] bytes = Encoding.UTF8.GetBytes(value + "\0");
        Pointer = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, Pointer, bytes.Length);
    }

    public IntPtr Pointer { get; }
    public void Dispose() { if (Pointer != IntPtr.Zero) Marshal.FreeHGlobal(Pointer); }

    public static string Read(IntPtr pointer)
    {
        if (pointer == IntPtr.Zero) return string.Empty;
        int length = 0;
        while (Marshal.ReadByte(pointer, length) != 0) length++;
        byte[] bytes = new byte[length];
        Marshal.Copy(pointer, bytes, 0, length);
        return Encoding.UTF8.GetString(bytes);
    }
}
