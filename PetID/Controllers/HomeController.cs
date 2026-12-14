using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetID.Data;
using PetID.Models;
using System.Diagnostics;
using System.Security.Claims;

namespace PetID.Controllers
{
    public class HomeController : Controller
    {
        private readonly PetIdDbContext _dbContext;
        private readonly IPasswordHasher<PetUser> _passwordHasher;

        public HomeController(PetIdDbContext dbContext, IPasswordHasher<PetUser> passwordHasher)
        {
            _dbContext = dbContext;
            _passwordHasher = passwordHasher;
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Login()
        {
            return View();
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var email = model.Email.Trim();
            var normalizedEmail = email.ToUpperInvariant();
            if (await _dbContext.Users.AnyAsync(user => user.NormalizedEmail == normalizedEmail))
            {
                ModelState.AddModelError(nameof(model.Email), "Ya existe una cuenta con este correo electrónico.");
                return View(model);
            }

            var user = new PetUser
            {
                Email = email,
                NormalizedEmail = normalizedEmail
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, model.Password);
            _dbContext.Users.Add(user);

            try
            {
                await _dbContext.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                if (!await _dbContext.Users.AnyAsync(account => account.NormalizedEmail == normalizedEmail))
                {
                    throw;
                }

                ModelState.AddModelError(nameof(model.Email), "Ya existe una cuenta con este correo electrónico.");
                return View(model);
            }

            TempData["RegistrationSuccess"] = "Tu cuenta fue creada. Ya puedes iniciar sesión.";
            return RedirectToAction(nameof(Login));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (ModelState.IsValid)
            {
                var normalizedEmail = model.Email.Trim().ToUpperInvariant();
                var user = await _dbContext.Users.SingleOrDefaultAsync(
                    account => account.NormalizedEmail == normalizedEmail);

                if (user is not null &&
                    _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, model.Password) != PasswordVerificationResult.Failed)
                {
                    var claims = new[] { new Claim(ClaimTypes.Name, user.Email) };
                    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                    await HttpContext.SignInAsync(
                        CookieAuthenticationDefaults.AuthenticationScheme,
                        new ClaimsPrincipal(identity));

                    return RedirectToAction(nameof(Dashboard));
                }

                ModelState.AddModelError("", "Email o contraseña inválidos");
            }

            return View(model);
        }

        [Authorize]
        public async Task<IActionResult> Dashboard()
        {
            var email = User.FindFirstValue(ClaimTypes.Name);
            var owner = await _dbContext.Users.SingleOrDefaultAsync(user => user.Email == email);
            if (owner is null) return Challenge();

            var now = DateTime.UtcNow;
            var monthStart = new DateTime(now.Year, now.Month, 1);
            var model = new DashboardViewModel
            {
                PetsCount = await _dbContext.Pets.CountAsync(pet => pet.OwnerId == owner.Id),
                ActiveNfcCount = await _dbContext.NfcIdentifiers.CountAsync(tag => tag.OwnerId == owner.Id && tag.IsActive),
                ScansThisMonth = await _dbContext.NfcScanEvents.CountAsync(scan => scan.NfcIdentifier.OwnerId == owner.Id && scan.ScannedAt >= monthStart && scan.ScannedAt < monthStart.AddMonths(1)),
                PendingAlerts = 0,
                UnassignedNfcCount = await _dbContext.NfcIdentifiers.CountAsync(tag => tag.OwnerId == owner.Id && tag.IsActive && tag.PetId == null),
                DisabledNfcCount = await _dbContext.NfcIdentifiers.CountAsync(tag => tag.OwnerId == owner.Id && !tag.IsActive)
            };

            model.Identifiers = await _dbContext.NfcIdentifiers.Where(tag => tag.OwnerId == owner.Id)
                .OrderByDescending(tag => tag.CreatedAt)
                .Select(tag => new NfcDashboardItem
                {
                    Id = tag.Id,
                    PublicId = tag.PublicId,
                    NfcUid = tag.NfcUid,
                    PetName = tag.Pet == null ? null : tag.Pet.Name,
                    IsActive = tag.IsActive,
                    CreatedAt = tag.CreatedAt,
                    LastActivity = _dbContext.NfcScanEvents.Where(scan => scan.NfcIdentifierId == tag.Id)
                        .Select(scan => (DateTime?)scan.ScannedAt).Max()
                }).ToListAsync();

            var chartStart = monthStart.AddMonths(-11);
            var monthGroups = await _dbContext.NfcScanEvents
                .Where(scan => scan.NfcIdentifier.OwnerId == owner.Id && scan.ScannedAt >= chartStart)
                .GroupBy(scan => new { scan.ScannedAt.Year, scan.ScannedAt.Month })
                .Select(group => new { group.Key.Year, group.Key.Month, Count = group.Count() })
                .ToListAsync();
            model.ScansByMonth = Enumerable.Range(0, 12).Select(offset =>
            {
                var month = new DateTime(now.Year, now.Month, 1).AddMonths(offset - 11);
                return new ScanMonthStat
                {
                    Label = month.ToString("MMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("es")),
                    Count = monthGroups.FirstOrDefault(group => group.Year == month.Year && group.Month == month.Month)?.Count ?? 0
                };
            }).ToList();

            var speciesGroups = await _dbContext.Pets.Where(pet => pet.OwnerId == owner.Id)
                .GroupBy(pet => pet.Species).Select(group => new { Species = group.Key, Count = group.Count() }).ToListAsync();
            var largestSpeciesCount = speciesGroups.Select(group => group.Count).DefaultIfEmpty().Max();
            model.PetsBySpecies = speciesGroups.OrderByDescending(group => group.Count).Select(group => new SpeciesStat
            {
                Species = group.Species,
                Count = group.Count,
                Percent = largestSpeciesCount == 0 ? 0 : (int)Math.Round(group.Count * 100d / largestSpeciesCount)
            }).ToList();
            model.RecentScans = await _dbContext.NfcScanEvents
                .Where(scan => scan.NfcIdentifier.OwnerId == owner.Id)
                .OrderByDescending(scan => scan.ScannedAt).Take(8)
                .Select(scan => new RecentScanItem
                {
                    PetName = scan.NfcIdentifier.Pet == null ? "Identificador sin mascota" : scan.NfcIdentifier.Pet.Name,
                    ScannedAt = scan.ScannedAt
                }).ToListAsync();
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}

