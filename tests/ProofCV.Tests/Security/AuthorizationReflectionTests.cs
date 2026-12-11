using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ProofCV.Tests.Security;

public class AuthorizationReflectionTests
{
    // Every controller action in the web assembly must carry [Authorize] or [AllowAnonymous] (on the action or the class).
    [Fact]
    public void EveryAction_HasExplicitAuthorization()
    {
        var offenders = new List<string>();
        foreach (var type in typeof(Program).Assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t)))
        {
            var classOk = type.GetCustomAttributes<AuthorizeAttribute>(true).Any() || type.GetCustomAttributes<AllowAnonymousAttribute>(true).Any();
            foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Where(m => m.GetCustomAttribute<NonActionAttribute>() is null))
            {
                var ok = classOk || m.GetCustomAttributes<AuthorizeAttribute>(true).Any() || m.GetCustomAttributes<AllowAnonymousAttribute>(true).Any();
                if (!ok) offenders.Add($"{type.Name}.{m.Name}");
            }
        }
        Assert.True(offenders.Count == 0, "Actions without authorization attribute: " + string.Join(", ", offenders));
    }
}
