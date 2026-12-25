using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace MorphCursor.App.Services;

// This class does not enroll trust. The only input is this assembly's
// display-only host, signed once with a process-local, nonexportable key.
internal static class PointerSigning
{
    private const string Resource = "MorphCursor.PointerHost.exe";
    internal const string Subject = "CN=MorphCursor Local Pointer Display";
    internal const string CodeSigning = "1.3.6.1.5.5.7.3.3";
    internal static bool Available => typeof(PointerSigning).Assembly.GetManifestResourceInfo(Resource) != null;

    internal static byte[] CreateDisplayCopy(string newFile)
    {
        using var payload = typeof(PointerSigning).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException("此版本未包含指针组件。");
        using (var file = new FileStream(newFile, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            payload.CopyTo(file);
            file.Flush(true);
        }
        using var key = CngKey.Create(CngAlgorithm.Rsa, null, new CngKeyCreationParameters
        {
            Provider = CngProvider.MicrosoftSoftwareKeyStorageProvider,
            KeyUsage = CngKeyUsages.Signing,
            ExportPolicy = CngExportPolicies.None,
            Parameters = { new CngProperty("Length", BitConverter.GetBytes(3072), CngPropertyOptions.None) }
        });
        if (!key.IsEphemeral || key.ExportPolicy != CngExportPolicies.None)
            throw new CryptographicException("未能创建一次性签名密钥。");
        using var rsa = new RSACng(key);
        var request = new CertificateRequest(Subject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            new OidCollection { new Oid(CodeSigning) }, true));
        var now = DateTimeOffset.UtcNow;
        // CreateSelfSigned copies a private key on some runtimes. Bind a
        // borrowed CNG handle instead, without ever exporting key material.
        using var handle = key.Handle;
        using var certificate = request.Create(request.SubjectName,
            X509SignatureGenerator.CreateForRSA(rsa, RSASignaturePadding.Pkcs1),
            now.AddMinutes(-5), now.AddYears(1), RandomNumberGenerator.GetBytes(16));
        var context = new KeyContext
        {
            Size = (uint)Marshal.SizeOf<KeyContext>(),
            Handle = handle.DangerousGetHandle(),
            Spec = uint.MaxValue // CERT_NCRYPT_KEY_SPEC
        };
        if (!CertSetCertificateContextProperty(certificate.Handle, 5, 1, ref context))
            throw new System.ComponentModel.Win32Exception();
        SignEmbeddedCopy(newFile, certificate);
        using var embedded = X509Certificate.CreateFromSignedFile(newFile);
        using var actual = new X509Certificate2(embedded);
        if (!actual.RawData.AsSpan().SequenceEqual(certificate.RawData))
            throw new CryptographicException("指针组件签名与本次生成的证书不匹配。");
        return certificate.RawData;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyContext { internal uint Size; internal nint Handle; internal uint Spec; }

    [DllImport("crypt32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool CertSetCertificateContextProperty(nint certificate, uint property, uint flags,
        ref KeyContext context);

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct FileInfo { internal uint Size; internal char* Name; internal nint Handle; }
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct SubjectInfo { internal uint Size; internal uint* Index; internal uint Type; internal FileInfo* File; }
    [StructLayout(LayoutKind.Sequential)]
    private struct CertInfo { internal uint Size; internal nint Context; internal uint Policy; internal nint Store; }
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct Signer { internal uint Size, Type; internal CertInfo* Info; internal nint Owner; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Signature { internal uint Size, Algorithm, Attributes; internal nint AuthCode, Authenticated, Unauthenticated; }

    [DllImport("mssign32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int SignerSignEx(uint flags, ref SubjectInfo subject, ref Signer signer, ref Signature signature,
        nint provider, nint timestamp, nint request, nint sip, out nint result);

    [DllImport("mssign32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int SignerFreeSignerContext(nint context);

    private static unsafe void SignEmbeddedCopy(string file, X509Certificate2 certificate)
    {
        fixed (char* name = file)
        {
            uint index = 0;
            var input = new FileInfo { Size = (uint)sizeof(FileInfo), Name = name };
            var subject = new SubjectInfo { Size = (uint)sizeof(SubjectInfo), Index = &index, Type = 1, File = &input };
            var cert = new CertInfo { Size = (uint)sizeof(CertInfo), Context = certificate.Handle, Policy = 2 };
            var signer = new Signer { Size = (uint)sizeof(Signer), Type = 2, Info = &cert };
            var signature = new Signature { Size = (uint)sizeof(Signature), Algorithm = 0x800c }; // SHA-256
            var hr = SignerSignEx(0, ref subject, ref signer, ref signature, 0, 0, 0, 0, out var context);
            GC.KeepAlive(certificate);
            if (context != 0) SignerFreeSignerContext(context);
            Marshal.ThrowExceptionForHR(hr);
        }
    }
}
