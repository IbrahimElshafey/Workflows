using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ResumableFunctions.Admin.UI.Models;
using ResumableFunctions.Admin.UI.Services;

namespace ResumableFunctions.Admin.UI.Controllers
{
    [Area("ResumableFunctionsAdmin")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [Route("[controller]")]
    public class InstancesController : Controller
    {
        private readonly IAdminQueryService _queryService;
        private readonly IAdminCommandService _commandService;
        private readonly ResumableFunctionsAdminUIOptions _options;

        public InstancesController(
            IAdminQueryService queryService,
            IAdminCommandService commandService,
            IOptions<ResumableFunctionsAdminUIOptions> options)
        {
            _queryService = queryService ?? throw new ArgumentNullException(nameof(queryService));
            _commandService = commandService ?? throw new ArgumentNullException(nameof(commandService));
            _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        }

        [HttpGet("")]
        [HttpGet("Index")]
        public async Task<IActionResult> Index(InstanceFilterViewModel filter, CancellationToken ct)
        {
            if (!ModelState.IsValid) return View(new InstanceListViewModel { Filter = filter });
            var model = await _queryService.QueryInstancesAsync(filter, _options.PageSize, _options.MaxPageSize, ct);
            return View(model);
        }

        [HttpGet("Detail/{id:guid}")]
        public async Task<IActionResult> Detail(Guid id, CancellationToken ct)
        {
            var canExecuteActions = _options.EnableWriteActions && _commandService.CanExecuteActions;
            var model = await _queryService.GetInstanceDetailAsync(id, canExecuteActions, ct);
            if (model == null) return NotFound();

            model.CanStop &= model.CanExecuteActions && _commandService.CanStop;
            model.CanDispatchSignal = model.CanExecuteActions && _commandService.CanDispatchSignal;
            model.CanRetryCompensation = _options.EnableWriteActions && _commandService.CanRetryCompensation;
            return View(model);
        }
    }
}
