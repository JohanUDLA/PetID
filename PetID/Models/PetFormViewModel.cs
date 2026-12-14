using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace PetID.Models;

public class PetFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Escribe el nombre de la mascota.")]
    [StringLength(100)]
    [Display(Name = "Nombre")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe la especie.")]
    [StringLength(50)]
    [Display(Name = "Especie")]
    public string Species { get; set; } = string.Empty;

    [StringLength(100)]
    [Display(Name = "Raza")]
    public string? Breed { get; set; }

    [StringLength(1000)]
    [Display(Name = "Descripción")]
    public string? Description { get; set; }

    [StringLength(254)]
    [Display(Name = "Contacto público autorizado (teléfono o correo)")]
    public string? PublicContact { get; set; }

    [Display(Name = "Mascota extraviada")]
    public bool IsLost { get; set; }

    [Display(Name = "Fotografía")]
    public IFormFile? Photo { get; set; }

    public string? CurrentPhotoPath { get; set; }
}
