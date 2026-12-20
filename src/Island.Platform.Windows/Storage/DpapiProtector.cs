using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Island.Core.Storage;

namespace Island.Platform.Windows.Storage;

/// <summary>Windows data protection: only the same Windows user can read the result.</summary>
public sealed class DpapiProtector : IDataProtector
{
    private const int UiForbidden = 0x1;

    public byte[] Protect(byte[] data) => Run(data, protect: true);

    public byte[] Unprotect(byte[] data) => Run(data, protect: false);

    private static byte[] Run(byte[] data, bool protect)
    {
        var pinned = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            var input = new Blob { Length = data.Length, Data = pinned.AddrOfPinnedObject() };
            Blob output;
            bool done = protect
                ? CryptProtectData(ref input, null, 0, 0, 0, UiForbidden, out output)
                : CryptUnprotectData(ref input, 0, 0, 0, 0, UiForbidden, out output);
            if (!done)
                throw new CryptographicException(Marshal.GetLastPInvokeError());
            try
            {
                var result = new byte[output.Length];
                Marshal.Copy(output.Data, result, 0, output.Length);
                return result;
            }
            finally
            {
                LocalFree(output.Data);
            }
        }
        finally
        {
            pinned.Free();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob
    {
        public int Length;
        public nint Data;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(
        ref Blob data, string? description, nint entropy, nint reserved, nint prompt, int flags, out Blob result);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptUnprotectData(
        ref Blob data, nint description, nint entropy, nint reserved, nint prompt, int flags, out Blob result);

    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint memory);
}
