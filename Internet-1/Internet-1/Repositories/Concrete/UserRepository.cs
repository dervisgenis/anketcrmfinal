using Internet_1.Data;
using Internet_1.Models.Entities;
using Internet_1.Repositories.Abstract;
using Internet_1.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace Internet_1.Repositories.Concrete;

/// <summary>AspNetUsers tablosunun repository'si.</summary>
public class UserRepository : Repository<User>, IUserRepository
{
    public UserRepository(AppDbContext context) : base(context) { }

    public async Task<List<UserListItemViewModel>> GetListAsync(string? search, string? role)
    {
        var query = _dbSet.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(u => u.FullName.Contains(search) || (u.Email != null && u.Email.Contains(search)));

        // Seçilen roldeki kullanıcılar (AspNetUserRoles + AspNetRoles)
        if (!string.IsNullOrWhiteSpace(role))
            query = query.Where(u => _context.UserRoles.Any(ur => ur.UserId == u.Id &&
                                     _context.Roles.Any(r => r.Id == ur.RoleId && r.Name == role)));

        return await query
            .OrderByDescending(u => u.CreatedAt)
            .Select(u => new UserListItemViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? "",
                Roles = _context.UserRoles
                    .Where(ur => ur.UserId == u.Id)
                    .Join(_context.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name!)
                    .ToList(),
                IsActive = u.IsActive,
                SurveyCount = u.Surveys.Count,
                ResponseCount = u.Responses.Count,
                CreatedAt = u.CreatedAt,
                LastLoginAt = u.LastLoginAt
            })
            .ToListAsync();
    }

    /// <summary>
    /// Kullanıcıyı, oluşturduğu anketler ve bu anketlere verilen yanıtlarla birlikte siler.
    /// Rol kayıtları (AspNetUserRoles) cascade ile silinir.
    /// Kullanıcının başka anketlere verdiği yanıtlar anonim olarak kalır (SetNull).
    /// </summary>
    public async Task DeleteWithDetailsAsync(int id)
    {
        await using var tx = await _context.Database.BeginTransactionAsync();

        await _context.Answers.Where(a => a.SurveyResponse.Survey.UserId == id).ExecuteDeleteAsync();
        await _context.SurveyResponses.Where(r => r.Survey.UserId == id).ExecuteDeleteAsync();
        await _context.Surveys.Where(s => s.UserId == id).ExecuteDeleteAsync();
        await _dbSet.Where(u => u.Id == id).ExecuteDeleteAsync();

        await tx.CommitAsync();
    }
}
