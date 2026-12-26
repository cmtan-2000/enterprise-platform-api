using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MediatR;

namespace EnterprisePlatform.Application.Features.Auth.Logout;

public sealed record LogoutCommand(
    string RefreshToken
) : IRequest<Unit>;
