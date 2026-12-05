using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IAuthCookieService
{
    Task SignInAsync(User user, bool profileIncomplete = false);
    Task SignOutAsync();
}

