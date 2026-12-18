using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace PrefixLauncher.Services;

/// Постоянный ключ этого компьютера. Не хранится в настройках, а каждый раз вычисляется из MachineGuid Windows,
/// поэтому удаление настроек или переустановка лаунчера его не меняют. Сам MachineGuid никуда не уходит: только его хеш.
/// Публичный ID друга («PX-XXXX-XXXX») сервер выводит из этого ключа, так что сменить его нельзя.
public static class DeviceId
{
    public static string Key { get; } = Compute();

    static string Compute()
    {
        var guid = "";
        try
        {
            using var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
                .OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            guid = k?.GetValue("MachineGuid") as string ?? "";
        }
        catch { }
        if (string.IsNullOrWhiteSpace(guid)) guid = Environment.MachineName;
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("prefix-launcher|device|" + guid))).ToLowerInvariant();
    }
}
