using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetID.Data;
using PetID.Models;
using System.Security.Claims;

namespace PetID.Controllers;

[Authorize]
public class PetsController : Controller
{
    private const long MaxPhotoBytes = 5 * 1024 * 1024;
    private readonly PetIdDbContext _db;
    private readonly IWebHostEnvironment _environment;

    public PetsController(PetIdDbContext db, IWebHostEnvironment environment)
    {
        _db = db;
        _environment = environment;
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index()
    {
        var ownerId = await GetOwnerIdAsync();
        if (ownerId is null) return Challenge();
        var pets = await _db.Pets.Include(pet => pet.NfcIdentifiers)
            .Where(pet => pet.OwnerId == ownerId.Value)
            .OrderBy(pet => pet.Name).ToListAsync();
        return View(pets);
    }

    [HttpGet]
    public IActionResult Create() => View("Form", new PetFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PetFormViewModel model)
    {
        var ownerId = await GetOwnerIdAsync();
        if (ownerId is null) return Challenge();
        if (!await ValidatePhotoAsync(model.Photo)) return View("Form", model);
        if (!ModelState.IsValid) return View("Form", model);

        var pet = new PetProfile
        {
            OwnerId = ownerId.Value,
            Name = model.Name.Trim(),
            Species = model.Species.Trim(),
            Breed = Normalize(model.Breed),
            Description = Normalize(model.Description),
            PublicContact = Normalize(model.PublicContact),
            IsLost = model.IsLost,
            PhotoPath = await SavePhotoAsync(model.Photo)
        };
        _db.Pets.Add(pet);
        await _db.SaveChangesAsync();
        TempData["Success"] = "¡Listo! El perfil de tu mascota se guardó correctamente 🐾";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Details(int id)
    {
        var pet = await OwnedPets().Include(item => item.NfcIdentifiers).SingleOrDefaultAsync(item => item.Id == id);
        return pet is null ? NotFound() : View(pet);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var pet = await OwnedPets().SingleOrDefaultAsync(item => item.Id == id);
        if (pet is null) return NotFound();
        return View("Form", new PetFormViewModel
        {
            Id = pet.Id,
            Name = pet.Name,
            Species = pet.Species,
            Breed = pet.Breed,
            Description = pet.Description,
            PublicContact = pet.PublicContact,
            IsLost = pet.IsLost,
            CurrentPhotoPath = pet.PhotoPath
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, PetFormViewModel model)
    {
        if (model.Id != id) return BadRequest();
        var pet = await OwnedPets().SingleOrDefaultAsync(item => item.Id == id);
        if (pet is null) return NotFound();
        if (!await ValidatePhotoAsync(model.Photo))
        {
            model.CurrentPhotoPath = pet.PhotoPath;
            return View("Form", model);
        }
        if (!ModelState.IsValid)
        {
            model.CurrentPhotoPath = pet.PhotoPath;
            return View("Form", model);
        }

        pet.Name = model.Name.Trim();
        pet.Species = model.Species.Trim();
        pet.Breed = Normalize(model.Breed);
        pet.Description = Normalize(model.Description);
        pet.PublicContact = Normalize(model.PublicContact);
        pet.IsLost = model.IsLost;
        var previousPhotoPath = pet.PhotoPath;
        if (model.Photo is not null)
        {
            pet.PhotoPath = await SavePhotoAsync(model.Photo);
        }
        await _db.SaveChangesAsync();
        if (model.Photo is not null) RemovePhoto(previousPhotoPath);
        TempData["Success"] = "¡Listo! Los datos de tu mascota se actualizaron correctamente 🐾";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetLostStatus(int id, string? returnUrl = null)
    {
        var pet = await OwnedPets().SingleOrDefaultAsync(item => item.Id == id);
        if (pet is null) return NotFound();

        pet.IsLost = !pet.IsLost;
        await _db.SaveChangesAsync();
        TempData["Success"] = pet.IsLost
            ? $"⚠️ Has marcado a {pet.Name} como extraviada. Su perfil público NFC ha sido actualizado."
            : $"✅ ¡Qué buena noticia! {pet.Name} ha sido marcado como encontrado.";

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var pet = await OwnedPets().Include(item => item.NfcIdentifiers).SingleOrDefaultAsync(item => item.Id == id);
        if (pet is null) return NotFound();
        foreach (var identifier in pet.NfcIdentifiers)
        {
            identifier.PetId = null;
        }
        _db.Pets.Remove(pet);
        await _db.SaveChangesAsync();
        RemovePhoto(pet.PhotoPath);
        TempData["Success"] = "El perfil se eliminó y sus identificadores quedaron sin asignar.";
        return RedirectToAction(nameof(Index));
    }

    private IQueryable<PetProfile> OwnedPets()
    {
        var email = User.FindFirstValue(ClaimTypes.Name);
        return _db.Pets.Where(pet => pet.Owner.Email == email);
    }

    private async Task<int?> GetOwnerIdAsync()
    {
        var email = User.FindFirstValue(ClaimTypes.Name);
        if (string.IsNullOrWhiteSpace(email)) return null;
        return await _db.Users.Where(user => user.NormalizedEmail == email.ToUpperInvariant())
            .Select(user => (int?)user.Id).SingleOrDefaultAsync();
    }

    private async Task<bool> ValidatePhotoAsync(IFormFile? photo)
    {
        if (photo is null || photo.Length == 0) return true;
        var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();
        var expectedContentType = extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => string.Empty
        };
        var header = new byte[12];
        await using var stream = photo.OpenReadStream();
        var bytesRead = await stream.ReadAsync(header);
        var validHeader = extension switch
        {
            ".jpg" or ".jpeg" => bytesRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".png" => bytesRead >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".webp" => bytesRead >= 12 && header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };
        var valid = photo.Length <= MaxPhotoBytes && photo.ContentType == expectedContentType && validHeader;
        if (!valid) ModelState.AddModelError(nameof(PetFormViewModel.Photo), "Usa una imagen JPG, PNG o WEBP válida de máximo 5 MB.");
        return valid;
    }

    private async Task<string?> SavePhotoAsync(IFormFile? photo)
    {
        if (photo is null || photo.Length == 0) return null;
        var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var directory = Path.Combine(_environment.WebRootPath, "uploads", "pets");
        Directory.CreateDirectory(directory);
        await using var stream = System.IO.File.Create(Path.Combine(directory, fileName));
        await photo.CopyToAsync(stream);
        return $"/uploads/pets/{fileName}";
    }

    private void RemovePhoto(string? photoPath)
    {
        if (string.IsNullOrWhiteSpace(photoPath) || !photoPath.StartsWith("/uploads/pets/", StringComparison.Ordinal)) return;
        var fileName = Path.GetFileName(photoPath);
        var path = Path.Combine(_environment.WebRootPath, "uploads", "pets", fileName);
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
