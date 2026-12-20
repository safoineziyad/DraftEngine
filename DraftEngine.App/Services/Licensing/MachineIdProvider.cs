using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace DraftEngine.App.Services.Licensing;

/// <summary>Hashes the Windows installation identifier; it is used locally and never transmitted.</summary>
public sealed class MachineIdProvider : IMachineIdProvider
{
    public string CurrentMachineId
    {
        get
        {
            var machineGuid = Registry.GetValue(
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography",
                "MachineGuid",
                null) as string;
            if (string.IsNullOrWhiteSpace(machineGuid))
            {
                throw new InvalidOperationException("The Windows installation identifier is unavailable.");
            }

            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(machineGuid));
            return Convert.ToHexString(hash);
        }
    }
}
