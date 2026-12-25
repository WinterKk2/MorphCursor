using System.IO;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text.Json;
using System.Windows;
using MessageBox = System.Windows.MessageBox;

namespace MorphCursor.App.Services;

// Only reached via an explicit settings action. No supplied path, certificate,
// key, script or other command-line input is accepted by the elevated process.
internal static class LocalPointerSetup
{
    internal const string Install = "--install-local-pointer";
    internal const string Remove = "--remove-local-pointer";
    internal const string Receipt = "MorphCursor.local-signing.json";
    internal static string Folder => Path.GetDirectoryName(PointerHost.InstalledPath)!;
    internal static bool HasReceipt => File.Exists(Path.Combine(Folder, Receipt));
    private const string Admins = "S-1-5-32-544";
    private const string SystemAccount = "S-1-5-18";
    private const string TrustedInstaller = "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";

    internal static int Run(bool remove)
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
                return 5;

            string notice = remove
                ? "将从本机受信任的根证书颁发机构中移除本次安装的证书，并卸载指针显示组件。"
                    + "\n\n所有用户都将改用原来的备用指针。不会移除其他证书。"
                : "将为内置的辅助指针显示组件生成一次性签名，并安装到 Program Files。"
                    + "\n\n这会向 Windows 的「本地计算机 → 受信任的根证书颁发机构」添加一张有效期一年的自签名代码签名证书，影响本机所有用户。"
                    + "\n\n私钥仅用于此次签名，不保存。关闭开关会停用组件，移除证书请使用「卸载组件和证书」。"
                    + "\n\n仅在你信任此版本且有权管理这台电脑时继续。";
            if (MessageBox.Show(notice, remove ? "卸载 MorphCursor 辅助显示" : "安装并信任 MorphCursor 辅助显示",
                    MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) != MessageBoxResult.OK)
                return 1223;

            var dir = new DirectoryInfo(Folder);
            CheckDirectory(dir.Parent!, remove);
            CheckDirectory(dir, remove);
            // Serialize changes across Windows sessions during installation or removal.
            using var lease = new FileStream(Path.Combine(Folder, ".setup.lock"), FileMode.CreateNew,
                FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            using var store = new X509Store(StoreName.Root, StoreLocation.LocalMachine);
            store.Open(OpenFlags.ReadWrite | OpenFlags.OpenExistingOnly);
            if (remove) RemoveFiles(Folder, store);
            else InstallFiles(Folder, store, PointerHost.IsTrusted);
            return 0;
        }
        catch (Exception ex)
        {
            var more = HasReceipt ? "\n请关闭正在使用该组件的实例，再用「卸载组件和证书」清理。" : "";
            MessageBox.Show($"操作未完成。{ex.Message}{more}\n错误码 0x{ex.HResult:X8}",
                "MorphCursor 辅助显示", MessageBoxButton.OK, MessageBoxImage.Error);
            return 1;
        }
    }

    private static void CheckDirectory(DirectoryInfo dir, bool removing)
    {
        if (!dir.Exists && !removing)
        {
            var security = new DirectorySecurity();
            security.SetSecurityDescriptorSddlForm("O:BAD:P(A;OICI;FA;;;BA)(A;OICI;FA;;;SY)(A;OICI;0x1200a9;;;BU)");
            dir.Create(security);
            dir.Refresh();
        }
        if (!dir.Exists || dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("安装路径不可用或被重定向。");
        var acl = dir.GetAccessControl();
        if (acl.GetOwner(typeof(SecurityIdentifier))?.Value is not (Admins or SystemAccount or TrustedInstaller))
            throw new UnauthorizedAccessException("组件目录的所有者不符合安全要求。");
        const FileSystemRights change = FileSystemRights.Write | FileSystemRights.Delete |
            FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions |
            FileSystemRights.TakeOwnership | (FileSystemRights)0x50000000;
        foreach (FileSystemAccessRule rule in acl.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            if (rule.AccessControlType != AccessControlType.Allow || (rule.FileSystemRights & change) == 0 ||
                rule.IdentityReference.Value is Admins or SystemAccount or TrustedInstaller) continue;
            if (rule.IdentityReference.Value == "S-1-3-0" && rule.PropagationFlags.HasFlag(PropagationFlags.InheritOnly))
                continue;
            throw new UnauthorizedAccessException("组件目录允许普通账户写入，已停止安装。");
        }
    }

    private sealed record LocalReceipt(byte[] Certificate, string ImageHash);

    // The test suite supplies an in-memory certificate store, never the machine store.
    internal static void InstallFiles(string folder, X509Store store, Func<string, bool> verify)
    {
        var image = Path.Combine(folder, "MorphCursor.PointerHost.exe");
        var receipt = Path.Combine(folder, Receipt);
        if (File.Exists(image) || File.Exists(receipt))
            throw new IOException("已存在组件或安装记录，无法覆盖。");
        var stage = Path.Combine(folder, $".pointer-{Guid.NewGuid():N}.exe");
        try
        {
            // The private key has already been released before trust is added.
            var raw = PointerSigning.CreateDisplayCopy(stage);
            using var cert = new X509Certificate2(raw);
            ValidateCertificate(cert);
            if (PointerHost.TrustStatus(stage) != unchecked((int)0x800B0109)) // CERT_E_UNTRUSTEDROOT
                throw new CryptographicException("Windows 未能验证待安装的签名。");
            var data = new LocalReceipt(raw, FileHash(stage));
            var bytes = JsonSerializer.SerializeToUtf8Bytes(data);
            // Durable receipt precedes enrollment so removal works after interruption.
            using (var output = new FileStream(receipt, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                output.Write(bytes);
                output.Flush(true);
            }
            try
            {
                store.Add(cert);
                if (!verify(stage)) throw new CryptographicException("Windows 不信任此签名。");
                File.Move(stage, image, overwrite: false);
            }
            catch
            {
                RemoveExactCertificate(store, cert);
                File.Delete(receipt);
                throw;
            }
        }
        finally { File.Delete(stage); }
    }

    internal static void RemoveFiles(string folder, X509Store store)
    {
        var image = Path.Combine(folder, "MorphCursor.PointerHost.exe");
        var receipt = Path.Combine(folder, Receipt);
        var info = new System.IO.FileInfo(receipt);
        if (!info.Exists || info.Length > 16384 || info.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("没有可核对的本地安装记录。");
        var data = JsonSerializer.Deserialize<LocalReceipt>(File.ReadAllBytes(receipt))
            ?? throw new IOException("本地安装记录无效。");
        using var cert = new X509Certificate2(data.Certificate);
        ValidateCertificate(cert);
        bool present = File.Exists(image);
        if (present && (File.GetAttributes(image).HasFlag(FileAttributes.ReparsePoint) ||
                        FileHash(image) != data.ImageHash))
            throw new IOException("组件已变化，无法确认归属。未自动删除。");
        RemoveExactCertificate(store, cert);
        if (present) File.Delete(image);
        File.Delete(receipt);
    }

    private static void ValidateCertificate(X509Certificate2 cert)
    {
        var usage = cert.Extensions.OfType<X509EnhancedKeyUsageExtension>().SingleOrDefault();
        if (cert.HasPrivateKey || cert.Subject != PointerSigning.Subject || cert.Subject != cert.Issuer ||
            cert.Extensions.OfType<X509BasicConstraintsExtension>().SingleOrDefault()?.CertificateAuthority != false ||
            cert.Extensions.OfType<X509KeyUsageExtension>().SingleOrDefault()?.KeyUsages != X509KeyUsageFlags.DigitalSignature ||
            usage?.EnhancedKeyUsages.Count != 1 || usage.EnhancedKeyUsages[0].Value != PointerSigning.CodeSigning)
            throw new CryptographicException("证书用途与指针显示组件不一致。");
    }

    private static void RemoveExactCertificate(X509Store store, X509Certificate2 cert)
    {
        var matches = store.Certificates.Find(X509FindType.FindByThumbprint, cert.Thumbprint, false);
        foreach (var item in matches)
        {
            using (item)
            {
                if (item.RawData.AsSpan().SequenceEqual(cert.RawData))
                    store.Remove(item);
            }
        }
    }

    private static string FileHash(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
