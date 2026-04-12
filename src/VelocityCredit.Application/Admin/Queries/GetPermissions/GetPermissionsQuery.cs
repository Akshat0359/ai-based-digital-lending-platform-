using System.Collections.Generic;
using VelocityCredit.Contracts.Admin;
using MediatR;

namespace VelocityCredit.Application.Admin.Queries.GetPermissions;

/// <summary>
/// Query that retrieves all permission definitions.
/// </summary>
public sealed record GetPermissionsQuery : IRequest<IEnumerable<PermissionDto>>;
