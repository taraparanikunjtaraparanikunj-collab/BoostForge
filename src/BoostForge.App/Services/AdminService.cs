using System.Security.Principal;
using BoostForge.Core.Services;

namespace BoostForge.App.Services;

public sealed class AdminService : IAdminService
{
    private bool? _cached;

    public bool IsAdministrator
    {
        get
        {
            if (_cached is { } value)
            {
                return value;
            }

            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(identity);
                _cached = principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception)
            {
                _cached = false;
            }

            return _cached.Value;
        }
    }
}
