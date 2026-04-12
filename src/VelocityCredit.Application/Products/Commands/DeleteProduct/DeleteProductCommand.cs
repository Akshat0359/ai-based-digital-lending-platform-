using VelocityCredit.Application.Common;
using MediatR;

namespace VelocityCredit.Application.Products.Commands.DeleteProduct;

/// <summary>
/// Command to soft delete a product.
/// </summary>
public record DeleteProductCommand(Guid Id) : IRequest<Result>;
