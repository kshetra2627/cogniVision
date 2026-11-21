using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace CogniVision.Security
{
    /// <summary>
    /// SPEC.md section 17.3: "The outer layer: the inner keystore is protected with Windows
    /// DPAPI (current user) via P/Invoke to crypt32.dll." Current-user scope: only the
    /// Windows account that encrypted the data can decrypt it (SPEC 17.2 threat model:
    /// protects against a lost/stolen laptop and another Windows user on the same machine).
    /// </summary>
    public static class DpapiProtector
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DataBlob
        {
            public int cbData;
            public IntPtr pbData;
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptProtectData(
            ref DataBlob pDataIn, string szDataDescr, IntPtr pOptionalEntropy,
            IntPtr pvReserved, IntPtr pPromptStruct, uint dwFlags, out DataBlob pDataOut);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptUnprotectData(
            ref DataBlob pDataIn, IntPtr ppszDataDescr, IntPtr pOptionalEntropy,
            IntPtr pvReserved, IntPtr pPromptStruct, uint dwFlags, out DataBlob pDataOut);

        private const uint CryptProtectUiForbidden = 0x1;
        private const string DataDescription = "CogniVision keystore";

        public static byte[] Protect(byte[] plaintext)
        {
            var inBlob = new DataBlob { cbData = plaintext.Length, pbData = Marshal.AllocHGlobal(plaintext.Length) };
            try
            {
                Marshal.Copy(plaintext, 0, inBlob.pbData, plaintext.Length);

                bool ok = CryptProtectData(ref inBlob, DataDescription, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out var outBlob);
                if (!ok)
                {
                    throw new CryptographicException($"CryptProtectData failed (Win32 error {Marshal.GetLastWin32Error()})");
                }

                try
                {
                    var result = new byte[outBlob.cbData];
                    Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
                    return result;
                }
                finally
                {
                    Marshal.FreeHGlobal(outBlob.pbData);
                }
            }
            finally
            {
                ZeroAndFree(inBlob.pbData, plaintext.Length);
            }
        }

        public static byte[] Unprotect(byte[] ciphertext)
        {
            var inBlob = new DataBlob { cbData = ciphertext.Length, pbData = Marshal.AllocHGlobal(ciphertext.Length) };
            try
            {
                Marshal.Copy(ciphertext, 0, inBlob.pbData, ciphertext.Length);

                bool ok = CryptUnprotectData(ref inBlob, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out var outBlob);
                if (!ok)
                {
                    throw new CryptographicException($"CryptUnprotectData failed (Win32 error {Marshal.GetLastWin32Error()})");
                }

                try
                {
                    var result = new byte[outBlob.cbData];
                    Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
                    return result;
                }
                finally
                {
                    ZeroAndFree(outBlob.pbData, outBlob.cbData);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(inBlob.pbData);
            }
        }

        private static void ZeroAndFree(IntPtr ptr, int length)
        {
            if (ptr == IntPtr.Zero) return;
            var zeros = new byte[length];
            Marshal.Copy(zeros, 0, ptr, length);
            Marshal.FreeHGlobal(ptr);
        }
    }
}
