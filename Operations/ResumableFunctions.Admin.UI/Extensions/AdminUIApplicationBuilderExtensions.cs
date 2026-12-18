using Microsoft.AspNetCore.Builder;

namespace ResumableFunctions.Admin.UI.Extensions;

public static class AdminUIApplicationBuilderExtensions
{
    public static IApplicationBuilder UseResumableFunctionsAdminUI(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseStaticFiles();
        app.UseEndpoints(endpoints => endpoints.MapControllers());
        return app;
    }
}
