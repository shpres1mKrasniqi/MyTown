using System.ComponentModel.DataAnnotations;

namespace MyTown.Infrastructure.Persistence.Mongo
{
    /// <summary>
    /// MongoDB settings (configuration section "Mongo").
    /// Validated when MongoDB is first used rather than at startup, so the API still starts without MongoDB;
    /// likes, comments, event reactions and proposal votes are unavailable until it is configured.
    /// </summary>
    public class MongoSettings
    {
        public const string SectionName = "Mongo";

        [Required(ErrorMessage = "Mongo:ConnectionString (MONGO_CONNECTION_STRING) is required.")]
        public string ConnectionString { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mongo:Database (MONGO_DATABASE) is required.")]
        public string Database { get; set; } = string.Empty;
    }
}
