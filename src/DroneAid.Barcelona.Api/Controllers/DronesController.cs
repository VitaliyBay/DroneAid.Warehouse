using DroneAid.Barcelona.Api.Contracts;
using DroneAid.Barcelona.Api.Contracts.Drones;
using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Infrastructure;
using DroneAid.Barcelona.Api.Inventory;
using DroneAid.Barcelona.Api.Models;
using DroneAid.Barcelona.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DroneAid.Barcelona.Api.Controllers;

[ApiController]
[Route("api/drones")]
[Authorize(Policy = Permissions.DronesView)]
public sealed class DronesController(DroneAidDbContext database, ILogger<DronesController> logger) : ControllerBase
{
    private const int MaxComponents = 100;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DroneSummaryResponse>>> List(
        [FromQuery] string? search,
        [FromQuery] DroneStatus? status,
        [FromQuery] DroneType? type,
        CancellationToken cancellationToken)
    {
        var query = database.Drones.AsNoTracking().AsQueryable();
        if (status is not null)
        {
            query = query.Where(drone => drone.Status == status);
        }

        if (type is not null)
        {
            query = query.Where(drone => drone.Type == type);
        }

        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            var upper = term.ToUpperInvariant();
            var lower = term.ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // Translated to SQL by EF Core (lower(...) LIKE ...), so the .NET culture does not apply.
            query = query.Where(drone =>
                drone.NormalizedCode.Contains(upper) || (drone.Nickname != null && drone.Nickname.ToLower().Contains(lower)));
#pragma warning restore CA1304, CA1311, CA1862
        }

        var drones = await query
            .OrderBy(drone => drone.NormalizedCode)
            .Select(drone => new DroneSummaryResponse(
                drone.Id,
                drone.Code,
                drone.Nickname,
                drone.Type,
                drone.Status,
                drone.Components.Count,
                drone.Issues.Count(issue => issue.Status == DroneIssueStatus.Open),
                drone.Videos.Count,
                drone.UpdatedAtUtc))
            .ToListAsync(cancellationToken);

        // Workflow order first (the status is stored as text, so it is ordered here), then by code.
        return Ok(drones.OrderBy(drone => drone.Status).ToList());
    }

    [HttpGet("summary")]
    public async Task<ActionResult<DroneStatusSummaryResponse>> Summary(CancellationToken cancellationToken)
    {
        var counts = await database.Drones.AsNoTracking()
            .GroupBy(drone => drone.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var typeCounts = await database.Drones.AsNoTracking()
            .GroupBy(drone => drone.Type)
            .Select(group => new { Type = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        int CountOfType(DroneType type) => typeCounts.Where(item => item.Type == type).Sum(item => item.Count);
        int CountOf(DroneStatus status) => counts.Where(item => item.Status == status).Sum(item => item.Count);
        return Ok(new DroneStatusSummaryResponse(
            counts.Sum(item => item.Count),
            CountOf(DroneStatus.ToOrder),
            CountOf(DroneStatus.ToAssemble),
            CountOf(DroneStatus.Assembled),
            CountOf(DroneStatus.InTesting),
            CountOf(DroneStatus.NeedsRepair),
            CountOf(DroneStatus.AwaitingShipment),
            CountOf(DroneStatus.Shipped),
            CountOf(DroneStatus.Delivered),
            CountOfType(DroneType.Analog),
            CountOfType(DroneType.Digital)));
    }

    [HttpGet("default-components/{type}")]
    public ActionResult<IReadOnlyList<ComponentInput>> DefaultComponents(DroneType type) =>
        Ok(DefaultComponentsFor(type));

    /// <summary>
    /// What the editor drop-downs offer: every component name of the default lists and every name already
    /// used on a drone, each with the models or notes known for it (default lists plus those used on drones).
    /// Sorted, without case-insensitive duplicates.
    /// </summary>
    [HttpGet("component-catalog")]
    public async Task<ActionResult<IReadOnlyList<ComponentCatalogEntry>>> ComponentCatalog(CancellationToken cancellationToken)
    {
        var used = await database.DroneComponents
            .AsNoTracking()
            .Select(item => new { item.Name, item.Detail })
            .Distinct()
            .ToListAsync(cancellationToken);

        var pairs = DroneBuildConfigurations.ComponentModels
            .Concat(used.Select(item => (item.Name, item.Detail)))
            .Select(pair => (Name: pair.Name.Trim(), Model: pair.Item2?.Trim()))
            .Where(pair => pair.Name.Length > 0)
            .ToList();

        var catalog = pairs
            .GroupBy(pair => pair.Name, StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new ComponentCatalogEntry(
                group.First().Name,
                group.Select(pair => pair.Model)
                    .Where(model => !string.IsNullOrEmpty(model))
                    .Select(model => model!)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(model => model, StringComparer.OrdinalIgnoreCase)
                    .ToList()))
            .ToList();
        return Ok(catalog);
    }

    /// <summary>
    /// The next sequential code, offered by the add-drone form. It is a suggestion, not a reservation:
    /// the user may save another code, and creating the drone checks uniqueness.
    /// </summary>
    [Authorize(Policy = Permissions.DronesEdit)]
    [HttpGet("next-code")]
    public async Task<ActionResult<NextDroneCodeResponse>> NextCode(CancellationToken cancellationToken)
    {
        var codes = await database.Drones.AsNoTracking()
            .Where(drone => drone.NormalizedCode.StartsWith(DroneCodes.Prefix))
            .Select(drone => drone.NormalizedCode)
            .ToListAsync(cancellationToken);
        return Ok(new NextDroneCodeResponse(DroneCodes.Next(codes)));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DroneDetailResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var drone = await LoadDrone(id, cancellationToken);
        return drone is null ? NotFound(Message(new ApiError("drone.notFound", "The drone could not be found."))) : Ok(ToDetail(drone));
    }

    [HttpGet("by-code/{code}")]
    public async Task<ActionResult<DroneDetailResponse>> GetByCode(string code, CancellationToken cancellationToken)
    {
        var normalized = Normalize(code);
        var drone = await database.Drones
            .Include(item => item.Components)
            .Include(item => item.Issues)
            .Include(item => item.Videos)
            .AsSplitQuery()
            .SingleOrDefaultAsync(item => item.NormalizedCode == normalized, cancellationToken);
        return drone is null
            ? NotFound(Message(new ApiError("drone.code.notFound", $"No drone has the code {code.Trim()}.", new { code = code.Trim() })))
            : Ok(ToDetail(drone));
    }

    [Authorize(Policy = Permissions.DronesEdit)]
    [HttpPost]
    public async Task<ActionResult<DroneDetailResponse>> Create(
        [FromBody] CreateDroneRequest request,
        CancellationToken cancellationToken)
    {
        var error = ValidateIdentity(request.Code, request.Nickname, request.Type, request.Status ?? DroneStatus.ToOrder);
        if (error is not null)
        {
            return BadRequest(Message(error));
        }

        var code = request.Code!.Trim();
        if (await CodeExists(code, null, cancellationToken))
        {
            return Conflict(Message(DuplicateCode(code)));
        }

        var inputs = request.Components ?? DefaultComponentsFor(request.Type!.Value);
        var componentError = ValidateComponents(inputs);
        if (componentError is not null)
        {
            return BadRequest(Message(componentError));
        }

        var drone = new Drone
        {
            Code = code,
            NormalizedCode = Normalize(code),
            Nickname = Clean(request.Nickname),
            Type = request.Type!.Value,
            Status = request.Status ?? DroneStatus.ToOrder
        };
        drone.Components.AddRange(ToComponents(inputs));
        database.Drones.Add(drone);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            // Another request took the code between the check above and the save: the unique index decides.
            return Conflict(Message(DuplicateCode(code)));
        }

        logger.LogInformation("Drone {DroneId} created ({Type})", drone.Id, drone.Type);
        return CreatedAtAction(nameof(Get), new { id = drone.Id }, ToDetail(drone));
    }

    [Authorize(Policy = Permissions.DronesEdit)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<DroneDetailResponse>> Update(
        Guid id,
        [FromBody] UpdateDroneRequest request,
        CancellationToken cancellationToken)
    {
        var drone = await LoadDrone(id, cancellationToken);
        if (drone is null)
        {
            return NotFound(Message(new ApiError("drone.notFound", "The drone could not be found.")));
        }

        var error = ValidateIdentity(request.Code, request.Nickname, request.Type, request.Status);
        if (error is not null)
        {
            return BadRequest(Message(error));
        }

        if (request.Status is null)
        {
            return BadRequest(Message(new ApiError("drone.status.required", "Choose a status for the drone.")));
        }

        var code = request.Code!.Trim();
        if (await CodeExists(code, id, cancellationToken))
        {
            return Conflict(Message(DuplicateCode(code)));
        }

        drone.Code = code;
        drone.NormalizedCode = Normalize(code);
        drone.Nickname = Clean(request.Nickname);
        drone.Type = request.Type!.Value;
        if (drone.Status != request.Status.Value)
        {
            drone.Status = request.Status.Value;
            drone.StatusChangedAtUtc = DateTimeOffset.UtcNow;
        }

        drone.UpdatedAtUtc = DateTimeOffset.UtcNow;
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Conflict(Message(DuplicateCode(code)));
        }

        logger.LogInformation("Drone {DroneId} updated (status {Status})", drone.Id, drone.Status);
        return Ok(ToDetail(drone));
    }

    [Authorize(Policy = Permissions.DronesEdit)]
    [HttpPut("{id:guid}/components")]
    public async Task<ActionResult<DroneDetailResponse>> ReplaceComponents(
        Guid id,
        [FromBody] ReplaceComponentsRequest request,
        CancellationToken cancellationToken)
    {
        var drone = await LoadDrone(id, cancellationToken);
        if (drone is null)
        {
            return NotFound(Message(new ApiError("drone.notFound", "The drone could not be found.")));
        }

        var inputs = request.Components ?? [];
        var error = ValidateComponents(inputs);
        if (error is not null)
        {
            return BadRequest(Message(error));
        }

        database.DroneComponents.RemoveRange(drone.Components);
        drone.Components.Clear();
        var replacements = ToComponents(inputs);
        foreach (var component in replacements)
        {
            component.DroneId = drone.Id;
        }

        database.DroneComponents.AddRange(replacements);
        drone.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Components of drone {DroneId} replaced ({Count} entries)", drone.Id, replacements.Count);
        return Ok(ToDetail(drone));
    }

    [Authorize(Policy = Permissions.DronesEdit)]
    [HttpPost("{id:guid}/issues")]
    public async Task<ActionResult<DroneDetailResponse>> AddIssue(
        Guid id,
        [FromBody] IssueRequest request,
        CancellationToken cancellationToken)
    {
        var drone = await LoadDrone(id, cancellationToken);
        if (drone is null)
        {
            return NotFound(Message(new ApiError("drone.notFound", "The drone could not be found.")));
        }

        var error = ValidateIssue(request);
        if (error is not null)
        {
            return BadRequest(Message(error));
        }

        var issue = new DroneIssue { DroneId = drone.Id };
        ApplyIssue(issue, request);
        database.DroneIssues.Add(issue);
        drone.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        return Ok(ToDetail(drone));
    }

    [Authorize(Policy = Permissions.DronesEdit)]
    [HttpPut("{id:guid}/issues/{issueId:guid}")]
    public async Task<ActionResult<DroneDetailResponse>> UpdateIssue(
        Guid id,
        Guid issueId,
        [FromBody] IssueRequest request,
        CancellationToken cancellationToken)
    {
        var drone = await LoadDrone(id, cancellationToken);
        var issue = drone?.Issues.SingleOrDefault(item => item.Id == issueId);
        if (drone is null || issue is null)
        {
            return NotFound(Message(new ApiError("issue.notFound", "The issue could not be found.")));
        }

        var error = ValidateIssue(request);
        if (error is not null)
        {
            return BadRequest(Message(error));
        }

        ApplyIssue(issue, request);
        drone.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        return Ok(ToDetail(drone));
    }

    [Authorize(Policy = Permissions.DronesEdit)]
    [HttpPost("{id:guid}/videos")]
    public async Task<ActionResult<DroneDetailResponse>> AddVideo(
        Guid id,
        [FromBody] VideoRequest request,
        CancellationToken cancellationToken)
    {
        var drone = await LoadDrone(id, cancellationToken);
        if (drone is null)
        {
            return NotFound(Message(new ApiError("drone.notFound", "The drone could not be found.")));
        }

        var error = ValidateVideo(request);
        if (error is not null)
        {
            return BadRequest(Message(error));
        }

        var video = new DroneVideo { DroneId = drone.Id };
        ApplyVideo(video, request);
        database.DroneVideos.Add(video);
        drone.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        return Ok(ToDetail(drone));
    }

    [Authorize(Policy = Permissions.DronesEdit)]
    [HttpPut("{id:guid}/videos/{videoId:guid}")]
    public async Task<ActionResult<DroneDetailResponse>> UpdateVideo(
        Guid id,
        Guid videoId,
        [FromBody] VideoRequest request,
        CancellationToken cancellationToken)
    {
        var drone = await LoadDrone(id, cancellationToken);
        var video = drone?.Videos.SingleOrDefault(item => item.Id == videoId);
        if (drone is null || video is null)
        {
            return NotFound(Message(new ApiError("video.notFound", "The video link could not be found.")));
        }

        var error = ValidateVideo(request);
        if (error is not null)
        {
            return BadRequest(Message(error));
        }

        ApplyVideo(video, request);
        drone.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        return Ok(ToDetail(drone));
    }

    [Authorize(Policy = Permissions.DronesEdit)]
    [HttpDelete("{id:guid}/videos/{videoId:guid}")]
    public async Task<ActionResult<DroneDetailResponse>> RemoveVideo(
        Guid id,
        Guid videoId,
        CancellationToken cancellationToken)
    {
        var drone = await LoadDrone(id, cancellationToken);
        var video = drone?.Videos.SingleOrDefault(item => item.Id == videoId);
        if (drone is null || video is null)
        {
            return NotFound(Message(new ApiError("video.notFound", "The video link could not be found.")));
        }

        database.DroneVideos.Remove(video);
        drone.Videos.Remove(video);
        drone.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Video link {VideoId} removed from drone {DroneId}", video.Id, drone.Id);
        return Ok(ToDetail(drone));
    }

    private static object Message(ApiError error) => error.ToBody();

    private static ApiError DuplicateCode(string code) =>
        new("drone.code.duplicate", $"A drone with the code {code} already exists.", new { code });

    private static string Normalize(string code) => code.Trim().ToUpperInvariant();

    private Task<Drone?> LoadDrone(Guid id, CancellationToken cancellationToken) =>
        database.Drones
            .Include(drone => drone.Components)
            .Include(drone => drone.Issues)
            .Include(drone => drone.Videos)
            .AsSplitQuery()
            .SingleOrDefaultAsync(drone => drone.Id == id, cancellationToken);

    private Task<bool> CodeExists(string code, Guid? exceptId, CancellationToken cancellationToken)
    {
        var normalized = Normalize(code);
        return database.Drones.AnyAsync(
            drone => drone.NormalizedCode == normalized && drone.Id != exceptId,
            cancellationToken);
    }

    private static List<ComponentInput> DefaultComponentsFor(DroneType type)
    {
        var configuration = DroneBuildConfigurations.Find(type.ToString())!;
        return configuration.Requirements
            .Select(requirement => new ComponentInput(requirement.ComponentName, requirement.Detail, (int)requirement.Quantity))
            .ToList();
    }

    private static List<DroneComponent> ToComponents(IReadOnlyList<ComponentInput> inputs) =>
        inputs.Select((input, index) => new DroneComponent
        {
            Name = input.Name!.Trim(),
            Detail = Clean(input.Detail),
            Quantity = input.Quantity,
            SortOrder = index
        }).ToList();

    private static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    /// <summary>An assembled drone has a name; before that its code is enough.</summary>
    private static bool NeedsNickname(DroneStatus status) => status is not (DroneStatus.ToOrder or DroneStatus.ToAssemble);

    private static ApiError? ValidateIdentity(string? code, string? nickname, DroneType? type, DroneStatus? status)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return new ApiError("drone.code.required", "Enter the drone code.");
        }

        if (code.Trim().Length > 50)
        {
            return new ApiError("drone.code.tooLong", "The drone code can have at most 50 characters.");
        }

        if (string.IsNullOrWhiteSpace(nickname) && status is { } chosen && NeedsNickname(chosen))
        {
            return new ApiError("drone.nickname.required", "Enter a nickname for the drone.");
        }

        if (nickname?.Trim().Length > 100)
        {
            return new ApiError("drone.nickname.tooLong", "The nickname can have at most 100 characters.");
        }

        return type is null ? new ApiError("drone.type.required", "Choose the drone type: Analog or Digital.") : null;
    }

    private static ApiError? ValidateComponents(IReadOnlyList<ComponentInput> inputs)
    {
        if (inputs.Count > MaxComponents)
        {
            return new ApiError("components.tooMany", $"A drone can have at most {MaxComponents} component entries.", new { max = MaxComponents });
        }

        foreach (var input in inputs)
        {
            if (string.IsNullOrWhiteSpace(input.Name))
            {
                return new ApiError("component.name.required", "Every component needs a name.");
            }

            if (input.Name.Trim().Length > 200 || (input.Detail?.Trim().Length ?? 0) > 500)
            {
                return new ApiError("component.tooLong", "A component name can have at most 200 characters and a detail note at most 500.");
            }

            if (input.Quantity < 1)
            {
                return new ApiError("component.quantity.invalid", $"The quantity for {input.Name.Trim()} must be a whole number of at least 1.", new { name = input.Name.Trim() });
            }
        }

        return null;
    }

    private static ApiError? ValidateIssue(IssueRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            return new ApiError("issue.title.required", "Enter a short title for the issue.");
        }

        if (request.Title.Trim().Length > 200 ||
            (request.Description?.Trim().Length ?? 0) > 2000 ||
            (request.ComponentName?.Trim().Length ?? 0) > 200)
        {
            return new ApiError("issue.tooLong", "The issue title can have at most 200 characters, the description 2000, and the component 200.");
        }

        return null;
    }

    private static ApiError? ValidateVideo(VideoRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Url) ||
            !Uri.TryCreate(request.Url.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps)
        {
            return new ApiError("video.url.invalid", "Enter a valid link that starts with https://.");
        }

        if (request.Url.Trim().Length > 2000 || (request.Label?.Trim().Length ?? 0) > 200)
        {
            return new ApiError("video.tooLong", "The link can have at most 2000 characters and the label 200.");
        }

        return null;
    }

    private static void ApplyIssue(DroneIssue issue, IssueRequest request)
    {
        issue.Title = request.Title!.Trim();
        issue.Description = Clean(request.Description);
        issue.ComponentName = Clean(request.ComponentName);
        var status = request.Status ?? issue.Status;
        if (status != issue.Status)
        {
            issue.Status = status;
            issue.ResolvedAtUtc = status == DroneIssueStatus.Resolved ? DateTimeOffset.UtcNow : null;
        }
    }

    private static void ApplyVideo(DroneVideo video, VideoRequest request)
    {
        video.Url = request.Url!.Trim();
        video.Label = Clean(request.Label);
        video.TestedOn = request.TestedOn;
    }

    private static DroneDetailResponse ToDetail(Drone drone) => new(
        drone.Id,
        drone.Code,
        drone.Nickname,
        drone.Type,
        drone.Status,
        drone.StatusChangedAtUtc,
        drone.CreatedAtUtc,
        drone.UpdatedAtUtc,
        drone.Components.OrderBy(item => item.SortOrder)
            .Select(item => new DroneComponentResponse(item.Id, item.Name, item.Detail, item.Quantity))
            .ToList(),
        drone.Issues.OrderBy(item => item.Status).ThenByDescending(item => item.ReportedAtUtc)
            .Select(item => new DroneIssueResponse(
                item.Id, item.Title, item.Description, item.ComponentName,
                item.Status, item.ReportedAtUtc, item.ResolvedAtUtc))
            .ToList(),
        drone.Videos.OrderByDescending(item => item.TestedOn ?? DateOnly.MinValue)
            .ThenByDescending(item => item.AddedAtUtc)
            .Select(item => new DroneVideoResponse(item.Id, item.Url, item.Label, item.TestedOn, item.AddedAtUtc))
            .ToList());
}
