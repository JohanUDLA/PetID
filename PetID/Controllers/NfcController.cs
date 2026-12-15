using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetID.Data;
using PetID.Models;
using System.Security.Claims;

namespace PetID.Controllers;

public class NfcController : Controller
{
    private readonly PetIdDbContext _db;

    public NfcController(PetIdDbContext db) => _db = db;

    [Authorize]
    public async Task<IActionResult> Index()
    {
        var ownerId = await GetOwnerIdAsync();
        if (ownerId is null) return Challenge();
        var identifiers = await _db.NfcIdentifiers.Include(tag => tag.Pet)
            .Where(tag => tag.OwnerId == ownerId.Value).OrderByDescending(tag => tag.CreatedAt).ToListAsync();
        ViewBag.Pets = await _db.Pets.Where(pet => pet.OwnerId == ownerId.Value).OrderBy(pet => pet.Name).ToListAsync();
        ViewBag.LastActivities = await _db.NfcScanEvents.Where(scan => scan.NfcIdentifier.OwnerId == ownerId.Value)
            .GroupBy(scan => scan.NfcIdentifierId)
            .Select(group => new { IdentifierId = group.Key, LastActivity = group.Max(scan => scan.ScannedAt) })
            .ToDictionaryAsync(item => item.IdentifierId, item => item.LastActivity);
        return View(identifiers);
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string? nfcUid)
    {
        var ownerId = await GetOwnerIdAsync();
        if (ownerId is null) return Challenge();
        if (!string.IsNullOrWhiteSpace(nfcUid) && (nfcUid.Length > 128 || await _db.NfcIdentifiers.AnyAsync(tag => tag.NfcUid == nfcUid.Trim())))
        {
            TempData["Error"] = "El UID NFC no es válido o ya está registrado.";
            return RedirectToAction(nameof(Index));
        }
        _db.NfcIdentifiers.Add(new NfcIdentifier { OwnerId = ownerId.Value, PublicId = Guid.NewGuid(), NfcUid = string.IsNullOrWhiteSpace(nfcUid) ? null : nfcUid.Trim(), IsActive = true });
        await _db.SaveChangesAsync();
        TempData["Success"] = "¡Identificador creado! Copia su enlace y grábalo con una aplicación NFC externa.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Link(int id, int petId)
    {
        var ownerId = await GetOwnerIdAsync();
        if (ownerId is null) return Challenge();
        var tag = await _db.NfcIdentifiers.SingleOrDefaultAsync(item => item.Id == id && item.OwnerId == ownerId.Value);
        var petExists = await _db.Pets.AnyAsync(pet => pet.Id == petId && pet.OwnerId == ownerId.Value);
        if (tag is null || !petExists) return NotFound();
        if (!tag.IsActive)
        {
            TempData["Error"] = "Activa el identificador antes de vincularlo a una mascota.";
            return RedirectToAction(nameof(Index));
        }
        if (tag.PetId.HasValue)
        {
            TempData["Error"] = "Este identificador ya está vinculado. Desvincúlalo antes de asignarlo a otra mascota.";
            return RedirectToAction(nameof(Index));
        }
        tag.PetId = petId;
        await _db.SaveChangesAsync();
        TempData["Success"] = "¡Listo! La asociación del identificador con tu mascota se guardó en PetID.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Unlink(int id)
    {
        var ownerId = await GetOwnerIdAsync();
        if (ownerId is null) return Challenge();
        var tag = await _db.NfcIdentifiers.SingleOrDefaultAsync(item => item.Id == id && item.OwnerId == ownerId.Value);
        if (tag is null) return NotFound();
        tag.PetId = null;
        await _db.SaveChangesAsync();
        TempData["Success"] = "El identificador se desvinculó y quedó disponible para otra mascota.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(int id, bool active)
    {
        var ownerId = await GetOwnerIdAsync();
        if (ownerId is null) return Challenge();
        var tag = await _db.NfcIdentifiers.SingleOrDefaultAsync(item => item.Id == id && item.OwnerId == ownerId.Value);
        if (tag is null) return NotFound();
        tag.IsActive = active;
        await _db.SaveChangesAsync();
        TempData["Success"] = active ? "Identificador activado." : "Identificador desactivado.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var ownerId = await GetOwnerIdAsync();
        if (ownerId is null) return Challenge();
        var tag = await _db.NfcIdentifiers.SingleOrDefaultAsync(item => item.Id == id && item.OwnerId == ownerId.Value);
        if (tag is null) return NotFound();

        _db.NfcIdentifiers.Remove(tag);
        await _db.SaveChangesAsync();
        TempData["Success"] = "El identificador NFC y su historial de accesos se eliminaron.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("nfc/{publicId:guid}")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Public(Guid publicId)
    {
        var tag = await _db.NfcIdentifiers.Include(item => item.Pet)
            .SingleOrDefaultAsync(item => item.PublicId == publicId);
        if (tag is null || !tag.IsActive || tag.Pet is null)
            return View("Public", new PublicPetViewModel { IsAvailable = false });

        _db.NfcScanEvents.Add(new NfcScanEvent { NfcIdentifierId = tag.Id, ScannedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync();
        var pet = tag.Pet;
        return View("Public", new PublicPetViewModel
        {
            IsAvailable = true,
            PetName = pet.Name,
            Species = pet.Species,
            Breed = pet.Breed,
            Description = pet.Description,
            PhotoPath = pet.PhotoPath,
            PublicContact = pet.PublicContact,
            IsLost = pet.IsLost
        });
    }

    private async Task<int?> GetOwnerIdAsync()
    {
        var email = User.FindFirstValue(ClaimTypes.Name);
        if (string.IsNullOrWhiteSpace(email)) return null;
        return await _db.Users.Where(user => user.NormalizedEmail == email.ToUpperInvariant())
            .Select(user => (int?)user.Id).SingleOrDefaultAsync();
    }
}
