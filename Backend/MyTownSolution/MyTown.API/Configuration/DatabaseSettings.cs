using System.ComponentModel.DataAnnotations;

namespace MyTown.API.Configuration;

/// <summary>SQL Server connection, read from ConnectionStrings:DefaultConnection. Validated at startup.</summary>
public sealed class DatabaseSettings
{
    public const string ConnectionStringName = "DefaultConnection";

    [Required(ErrorMessage = "ConnectionStrings:DefaultConnection (CONNECTION_STRING) is required.")]
    public string ConnectionString { get; set; } = string.Empty;
}
