using System.ComponentModel.DataAnnotations;

namespace MyTown.Application.Settings;

/// <summary>
/// Storage location for uploaded construction-permit documents (configuration section "FileStorage").
/// A relative path is resolved against the API's working directory.
/// </summary>
public class FileStorageSettings
{
    public const string SectionName = "FileStorage";

    [Required(ErrorMessage = "FileStorage:BasePath must not be empty.")]
    public string BasePath { get; set; } = "uploads";
}
