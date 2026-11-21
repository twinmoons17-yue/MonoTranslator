using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Infrastructure;

/// <summary>DPAPI（CurrentUser）加解密；固定熵绑定到本应用。</summary>
public sealed class DpapiSecretProtector : ISecretProtector
{
    private const int CryptProtectUiForbidden = 0x1;
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("MonoTranslator.ApiKey.v1");

    public byte[] Protect(ReadOnlySpan<byte> plaintext) => Transform(plaintext.ToArray(), protect: true);

    public byte[] Unprotect(ReadOnlySpan<byte> ciphertext) => Transform(ciphertext.ToArray(), protect: false);

    private static byte[] Transform(byte[] data, bool protect)
    {
        var inBlob = new DataBlob();
        var outBlob = new DataBlob();
        var entropyBlob = new DataBlob();

        try
        {
            inBlob.Size = data.Length;
            inBlob.Data = Marshal.AllocHGlobal(data.Length);
            Marshal.Copy(data, 0, inBlob.Data, data.Length);

            entropyBlob.Size = Entropy.Length;
            entropyBlob.Data = Marshal.AllocHGlobal(Entropy.Length);
            Marshal.Copy(Entropy, 0, entropyBlob.Data, Entropy.Length);

            var ok = protect
                ? CryptProtectData(ref inBlob, null, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out outBlob)
                : CryptUnprotectData(ref inBlob, IntPtr.Zero, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out outBlob);

            if (!ok)
            {
                throw new CryptographicException(Marshal.GetLastWin32Error());
            }

            var result = new byte[outBlob.Size];
            Marshal.Copy(outBlob.Data, result, 0, outBlob.Size);
            return result;
        }
        finally
        {
            if (inBlob.Data != IntPtr.Zero) Marshal.FreeHGlobal(inBlob.Data);
            if (entropyBlob.Data != IntPtr.Zero) Marshal.FreeHGlobal(entropyBlob.Data);
            if (outBlob.Data != IntPtr.Zero) LocalFree(outBlob.Data);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int Size;
        public IntPtr Data;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(
        ref DataBlob dataIn,
        string? description,
        ref DataBlob optionalEntropy,
        IntPtr reserved,
        IntPtr promptStruct,
        int flags,
        out DataBlob dataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(
        ref DataBlob dataIn,
        IntPtr description,
        ref DataBlob optionalEntropy,
        IntPtr reserved,
        IntPtr promptStruct,
        int flags,
        out DataBlob dataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr handle);
}
