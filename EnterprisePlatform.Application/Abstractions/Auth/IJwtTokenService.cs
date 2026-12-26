using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace EnterprisePlatform.Application.Abstractions.Auth
{
    public interface IJwtTokenService
    {
        string GenerateAccessToken(User user);
    }
}