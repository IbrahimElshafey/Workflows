using Microsoft.AspNetCore.Builder;

namespace Workflows.Admin.UI.Extensions;

public static class AdminUIApplicationBuilderExtensions
{
    public static IApplicationBuilder UseWorkflowsAdminUI(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseStaticFiles();
        app.UseEndpoints(endpoints => endpoints.MapControllers());
        return app;
    }
}
