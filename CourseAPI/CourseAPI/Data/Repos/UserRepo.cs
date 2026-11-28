using CourseAPI.Data.Repos.Interfaces;
using CourseAPI.Entities;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace CourseAPI.Data.Repos
{
    public class UserRepo(KursplassenDbContext db) : IUserRepo
    {
        public async Task<User?> GetUserByEmailAsync(string email) =>
            await db.Users.FirstOrDefaultAsync(u => u.Email == email);


        // Returnerer null hvis e-posten allerede er registrert.
        // Servicen sjekker e-posten først, men to samtidige registreringer kan begge passere den sjekken.
        public async Task<User?> CreateUserAsync(User user)
        {
            db.Users.Add(user);

            try
            {
                await db.SaveChangesAsync();
                return user;
            }
            catch (DbUpdateException ex) when (ex.InnerException is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry })
            {
                // Fjerner brukeren fra change trackeren, så den ikke prøves lagret på nytt ved en senere SaveChangesAsync
                db.Entry(user).State = EntityState.Detached;
                return null;
            }
        }

        public async Task<bool> EmailExistsAsync(string email) =>
            await db.Users.AnyAsync(u => u.Email == email);

    }
}
