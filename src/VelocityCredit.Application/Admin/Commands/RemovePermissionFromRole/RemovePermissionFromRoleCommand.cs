using System.Collections.Generic;
using VelocityCredit.Contracts.Admin;
using MediatR;

namespace VelocityCredit.Application.Admin.Commands.RemovePermissionFromRole;

/// <summary>
/// Command that detaches one or more permissions from a role.
/// </summary>
public sealed record RemovePermissionFromRoleCommand(
    Guid RoleId,
    IReadOnlyCollection<string> PermissionNames) : IRequest<RolePermissionsDto>;
