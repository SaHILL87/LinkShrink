using System.Reflection;
using LinkShrink.Domain.Aggregates;
using Xunit;

namespace LinkShrink.Tests.Api;

public sealed class LayerDependencyTests
{
    private static readonly Assembly AppAssembly = typeof(ShortUrl).Assembly;

    [Fact]
    public void DomainTypes_MustNotDependOnOuterLayersOrFrameworks()
    {
        string[] forbiddenPrefixes =
        [
            "LinkShrink.Application",
            "LinkShrink.Infrastructure",
            "LinkShrink.Api",
            "Microsoft.AspNetCore",
            "Microsoft.EntityFrameworkCore",
            "Microsoft.IdentityModel",
            "Npgsql",
            "StackExchange.Redis",
            "Microsoft.Extensions.Caching.Hybrid",
            "Microsoft.Extensions.Hosting",
            "Microsoft.Extensions.Options"
        ];

        AssertNoForbiddenDependencies("LinkShrink.Domain", forbiddenPrefixes);
    }

    [Fact]
    public void ApplicationTypes_MustNotDependOnInfrastructureApiOrWebFrameworks()
    {
        string[] forbiddenPrefixes =
        [
            "LinkShrink.Infrastructure",
            "LinkShrink.Api",
            "Microsoft.AspNetCore",
            "Microsoft.EntityFrameworkCore",
            "Microsoft.IdentityModel",
            "Npgsql",
            "StackExchange.Redis",
            "Microsoft.Extensions.Options"
        ];

        AssertNoForbiddenDependencies("LinkShrink.Application", forbiddenPrefixes);
    }

    private static void AssertNoForbiddenDependencies(string namespacePrefix, string[] forbiddenPrefixes)
    {
        var types = AppAssembly.GetTypes()
            .Where(t => t.Namespace is not null && t.Namespace.StartsWith(namespacePrefix, StringComparison.Ordinal))
            .ToArray();

        Assert.NotEmpty(types);

        foreach (var type in types)
        {
            var referenced = CollectReferencedTypes(type);
            foreach (var dep in referenced)
            {
                var fullName = dep.FullName;
                if (string.IsNullOrEmpty(fullName))
                {
                    continue;
                }

                foreach (var forbidden in forbiddenPrefixes)
                {
                    Assert.False(
                        fullName.StartsWith(forbidden, StringComparison.Ordinal),
                        $"Type '{type.FullName}' violates layer rule by referencing '{fullName}'.");
                }
            }
        }
    }

    private static IEnumerable<Type> CollectReferencedTypes(Type type)
    {
        const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        if (type.BaseType is not null)
        {
            yield return type.BaseType;
        }

        foreach (var iface in type.GetInterfaces())
        {
            yield return iface;
        }

        foreach (var field in type.GetFields(Flags))
        {
            yield return field.FieldType;
        }

        foreach (var prop in type.GetProperties(Flags))
        {
            yield return prop.PropertyType;
        }

        foreach (var ctor in type.GetConstructors(Flags))
        {
            foreach (var param in ctor.GetParameters())
            {
                yield return param.ParameterType;
            }
        }

        foreach (var method in type.GetMethods(Flags))
        {
            yield return method.ReturnType;
            foreach (var param in method.GetParameters())
            {
                yield return param.ParameterType;
            }
        }
    }
}
