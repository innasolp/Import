using Import.Settings.Interfaces;

namespace Import.Factory.Interfaces;

public static class FactoryExtensions
{
    private static string NormalizeTypeName(string name)
    {
        var backtickIndex = name.IndexOf('`');
        return backtickIndex >= 0 ? name[..backtickIndex] : name;
    }

    private static bool EqualsServiceTypeName(this Type actualType, string expected)
    {
        var actual = NormalizeTypeName(actualType.Name);

        return expected.Equals(actual, StringComparison.InvariantCultureIgnoreCase)
        || $"{expected}Factory".Equals(actual, StringComparison.InvariantCultureIgnoreCase)
        || $"{expected}Impl".Equals(actual, StringComparison.InvariantCultureIgnoreCase)
        || $"{expected}FactoryImpl".Equals(actual, StringComparison.InvariantCultureIgnoreCase);
    }

    private static T? GetFactoryByServiceSettings<T>(this IEnumerable<T> items, IServiceSettings serviceSettings)
     where T : IFactory
    {
        var expectedName = NormalizeTypeName(serviceSettings.ImplementationTypeName);

        return items.FirstOrDefault
          (i => i.GetServiceType().EqualsServiceTypeName(expectedName) ||
           i.GetType().EqualsServiceTypeName(expectedName));
    }

    public static T GetFactoryBySettings<T>(this IEnumerable<T> items, IImportSettingsProvider importSettingsProvider,
       IImportSettings importSettings, string key, string sourceName)
     where T : IFactory
    {
        if (!importSettingsProvider.TryGetServiceSettings(importSettings, key, out var serviceSettings)
        || string.IsNullOrEmpty(serviceSettings?.ImplementationTypeName))
            throw new InvalidDataException($"No settings {key} for type {typeof(T).Name}  for service {sourceName}.");

        return items.GetFactoryByServiceSettings(serviceSettings)
          ?? throw new InvalidDataException($"No service {key} of type {serviceSettings.ImplementationTypeName} for service {sourceName}.");
    }

    public static bool TryGetFactoryBySettings<T>(this IEnumerable<T> items, IImportSettingsProvider importSettingsProvider,
       IImportSettings importSettings, string key, out T? value)
     where T : IFactory
    {
        value = default;

        value = default;
        if (!importSettingsProvider.TryGetServiceSettings(importSettings, key, out var serviceSettings)
        || string.IsNullOrEmpty(serviceSettings?.ImplementationTypeName))
            return false;

        value = items.GetFactoryByServiceSettings(serviceSettings);
        return value != null;
    }

    public static T GetItemBySettings<T>(this IEnumerable<T> items, IImportSettingsProvider importSettingsProvider,
     IImportSettings importSettings, string key, string sourceName)
    {
        if (!importSettingsProvider.TryGetServiceSettings(importSettings, key, out var serviceSettings)
        || string.IsNullOrEmpty(serviceSettings?.ImplementationTypeName))
            throw new InvalidDataException($"No settings {key} for type {typeof(T).Name}  for service {sourceName}.");

        var expectedName = NormalizeTypeName(serviceSettings.ImplementationTypeName);

        return items.FirstOrDefault
          (i => NormalizeTypeName(i.GetType().Name).Equals(expectedName, StringComparison.InvariantCultureIgnoreCase))
          ?? throw new InvalidDataException($"No service {key} of type {serviceSettings.ImplementationTypeName} for service {sourceName}.");
    }

    public static bool TryGetItemBySettings<T>(this IEnumerable<T> items, IImportSettingsProvider importSettingsProvider,
     IImportSettings importSettings, string key, out T? value)
    {
        value = default;
        if (!importSettingsProvider.TryGetServiceSettings(importSettings, key, out var serviceSettings)
        || string.IsNullOrEmpty(serviceSettings?.ImplementationTypeName))
            return false;

        var expectedName = NormalizeTypeName(serviceSettings.ImplementationTypeName);

        value = items.FirstOrDefault
          (i =>
          {
              return NormalizeTypeName(i.GetType().Name).Equals(expectedName, StringComparison.InvariantCultureIgnoreCase);
          });

         return value != null;
    }

    public static T GetFactoryByTypeName<T>(this IEnumerable<T> factories, string implementationTypeName, string sourceName)
    {
        var expectedName = NormalizeTypeName(implementationTypeName);

        var matches = factories
          .Where(i => i.GetType().EqualsServiceTypeName(expectedName))
          .Take(2)
          .ToArray();

        return matches.Length switch
        {
            1 => matches[0],
            0 => throw new InvalidDataException($"No service of type {implementationTypeName} for service {sourceName}."),
            _ => throw new InvalidDataException($"Expected exactly one service of type {implementationTypeName} for service {sourceName}."),
        };
    }
    public static bool TryGetFactoryByTypeName<T>(this IEnumerable<T> factories, string implementationTypeName, out T? value)
    {
        value = default;
        var expectedName = NormalizeTypeName(implementationTypeName);

        var matches = factories
          .Where(i => i.GetType().EqualsServiceTypeName(expectedName))
          .Take(2)
          .ToArray();

        if (matches.Length != 0)
        {
            value = matches.First();
            return true;
        }

        return false;
    }

    public static bool TryGetFactoryByImplementationName<T>(this IEnumerable<T> factories, string implementationTypeName, out T? value)
    where T : IFactory
    {
        value = default;
        var expectedName = NormalizeTypeName(implementationTypeName);

        var matches = factories
          .Where(i => i.GetServiceType().EqualsServiceTypeName(expectedName))
          .Take(2)
          .ToArray();

        if (matches.Length != 0)
        {
            value = matches.First();
            return true;
        }

        return false;
    }

}