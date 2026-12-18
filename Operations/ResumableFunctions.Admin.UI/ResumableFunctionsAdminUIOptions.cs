namespace ResumableFunctions.Admin.UI
{
    /// <summary>
    /// Configuration options for the ResumableFunctions Admin UI module.
    /// </summary>
    public class ResumableFunctionsAdminUIOptions
    {
        /// <summary>
        /// Route prefix for the admin UI. Default is "admin".
        /// </summary>
        public string RoutePrefix { get; set; } = "admin";

        /// <summary>Optional host authorization policy applied to every admin action.</summary>
        public string? AuthorizationPolicy { get; set; }

        /// <summary>
        /// Default page size for list views. Default is 25.
        /// </summary>
        public int PageSize { get; set; } = 25;

        /// <summary>
        /// Maximum page size allowed. Default is 250.
        /// </summary>
        public int MaxPageSize { get; set; } = 250;

        /// <summary>
        /// If true, the admin UI will expose write actions (start, cancel, signal, compensate).
        /// Each action also requires the corresponding engine capability.
        /// Default is true.
        /// </summary>
        public bool EnableWriteActions { get; set; } = true;

        /// <summary>
        /// Database provider to use for the admin UI's own DbContext.
        /// Default is SQLite.
        /// </summary>
        public AdminDbProvider Provider { get; set; } = AdminDbProvider.Sqlite;
    }

    public enum AdminDbProvider
    {
        Sqlite,
        SqlServer,
        Postgres
    }
}