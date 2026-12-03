using System.Text.Json;
using Import.Catalog.Category.Interfaces;
using Import.Factory.Interfaces;
using Import.Interfaces;
using Import.Settings.Interfaces;
using Import.TreeItem;
using Microsoft.Extensions.Logging;

namespace Import.Catalog.Category.Service.Factory;

public abstract class CategoryServiceFactory<TLoadOptions, TCategoryService, TTreeItem, TCategory>(ILogger<TCategoryService> logger,
    IEnumerable<ILoaderServiceFactory<LoadData<TLoadOptions>>> loaderServiceFactories,
    IEnumerable<ITreeItemLoaderFactory<TTreeItem>> treeItemLoaderFactories,
    IEnumerable<IJsonFactory<ITreeItemLoader<TTreeItem>>> treeItemLoaderJsonFactories,
    IEnumerable<IJsonFactory<ITreeItemLoadOptions>> treeItemLoadOptionsFactories,
    IEnumerable<IFactory<ICategoryItemHandler<TCategory>>> categoryItemHandlerFactories,
    IImportServiceLogFactory? logFactory = null)
    : IServiceFactory
    where TTreeItem : TreeItem.TreeItem, new()
    where TCategory : ICategory, new()
    where TLoadOptions : class
    where TCategoryService : CategoryService<TLoadOptions, TTreeItem, TCategory>
{
    private static readonly JsonSerializerOptions _stageLoadDataSerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private const string LoadStages = "LoadStages";
    private const string Loader = "Loader";
    private const string CategoryItemHandler = "CategoryItemHandler";
    private readonly IEnumerable<ITreeItemLoaderFactory<TTreeItem>> _treeItemLoaderFactories = treeItemLoaderFactories;


    public IService Create(string name,
        IImportSource importSource,
        IImportSettingsProvider importSettingsProvider,
        IImportSettings importSettings)
    {
        if (!importSettingsProvider.TryGetService<LoadStageSettings[]>(importSettings, LoadStages, out var loadStagesSettings)
            || loadStagesSettings is null)
            throw new Exception($"Can't find {LoadStages}.");

        var treeItemLoaders = new List<ITreeItemLoader<TTreeItem>>(loadStagesSettings.Length);
        var treeItemLoadOptions = new List<ITreeItemLoadOptions>(loadStagesSettings.Length);
        var stageloadDataList = new List<CategoryStageOption<TLoadOptions>>();
        foreach (var stageSettings in loadStagesSettings)
        {
            if (string.IsNullOrEmpty(stageSettings.ItemLoaderTypeName))
                throw new InvalidDataException($"No tree item loader factory for type {stageSettings.ItemLoaderTypeName} for service {name}.");

            var treeItemLoader = GetTreeItemLoader(stageSettings, name);
            treeItemLoaders.Add(treeItemLoader);

            if(!treeItemLoadOptionsFactories.TryGetFactoryByTypeName(stageSettings.ItemOptionTypeName, out var treeItemLoadOptionsFactory)
                || treeItemLoadOptionsFactory == null)
                throw new InvalidDataException($"No tree item load options factory for type {stageSettings.ItemOptionTypeName} for service {name}.");
            var options = treeItemLoadOptionsFactory.Create(stageSettings.ItemOptionsJson);
            treeItemLoadOptions.Add(options);

            try
            {
                 var loadData = JsonSerializer.Deserialize<CategoryStageOption<TLoadOptions>>(
                     stageSettings.LoadDataJson.ToJsonString(),
                     _stageLoadDataSerializerOptions);
                 stageloadDataList.Add(loadData);
            }
            catch(Exception ex)
            {
                throw new InvalidDataException($"Failed to deserialize load data for service {name}.", ex);
            }
        }

        var serviceLogger = logFactory?.GetLogger(logger, name, importSource, importSettingsProvider, importSettings) ?? logger;

        var loaderFactory = loaderServiceFactories.GetFactoryBySettings(importSettingsProvider, importSettings, Loader, name)
            ?? throw new InvalidDataException($"Loader factory not found for service {name}.");
        var loader = loaderFactory.Create(name, importSettingsProvider, importSettings);

        var categoryItemHandlerFactory = categoryItemHandlerFactories.GetFactoryBySettings(importSettingsProvider, importSettings, CategoryItemHandler, name)
            ?? throw new InvalidDataException($"Category item handler factory not found for service {name}.");
        var categoryItemHandler = categoryItemHandlerFactory.Create(importSettingsProvider, importSettings);

        return Create(serviceLogger, name, loader, importSource.Name, importSource.Url,
            treeItemLoaders, 
            stageloadDataList,
            treeItemLoadOptions,
            categoryItemHandler, importSettingsProvider, importSettings);
    }

    private ITreeItemLoader<TTreeItem> GetTreeItemLoader(LoadStageSettings stageSettings, string name)
    {
        ITreeItemLoader<TTreeItem> treeItemLoader;
        if (_treeItemLoaderFactories.TryGetFactoryByTypeName(stageSettings.ItemLoaderTypeName, out var treeItemLoaderFactory)
                      && treeItemLoaderFactory != null)
            treeItemLoader = treeItemLoaderFactory.CreateTreeItemLoader();
        else if (stageSettings.LoaderOptionsJson == null)
            throw new InvalidDataException($"No options for tree item loader factory for type {stageSettings.ItemLoaderTypeName} for service {name}.");
        else if (treeItemLoaderJsonFactories.TryGetFactoryByTypeName(stageSettings.ItemLoaderTypeName, out var treeItemLoaderJsonFactory)
           && treeItemLoaderJsonFactory != null)
            treeItemLoader = treeItemLoaderJsonFactory.Create(stageSettings.LoaderOptionsJson);
        else
            throw new InvalidDataException($"Tree item loader factory for type {stageSettings.ItemLoaderTypeName} for service {name} not found.");
        return treeItemLoader;
    }

    public abstract Type GetServiceType();

    protected abstract TCategoryService Create(
        ILogger<TCategoryService> logger,
        string name,
        ILoaderService<LoadData<TLoadOptions>> loader,
        string sourceName,
        string url,
        IEnumerable<ITreeItemLoader<TTreeItem>> treeItemLoaders,
        IEnumerable<CategoryStageOption<TLoadOptions>> categoryStageLoadOptions, 
        IEnumerable<ITreeItemLoadOptions> stageTreeItemLoadOptions,
        ICategoryItemHandler<TCategory> categoryItemHandler,
        IImportSettingsProvider importSettingsProvider,
        IImportSettings importSettings);
}