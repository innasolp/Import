using System.Collections.Concurrent;
using Import.Catalog.Category.Interfaces;
using Import.Interfaces;
using Import.Service;
using Import.TreeItem;
using Microsoft.Extensions.Logging;

namespace Import.Catalog.Category.Service;

public abstract class CategoryService<TLoadOptions, TTreeCategory, TCategory> : ImportService<LoadData<TLoadOptions>>
    where TTreeCategory : ITreeItem
    where TCategory : ICategory, new()
    where TLoadOptions: class
{
    private const int ConcurrencyDegree = 8;
    private readonly object _visitedIdsLock = new();

    protected sealed record ImportCategory(
        TCategory Category,
        string CategorySourceUrl,
        string SourceName,
        string SourceUrl) : IImportCategory<TCategory>
    {
        public bool IsParent { get; init; }
    }

    public override string Name { get; }

    private readonly string _sourceName;
    private readonly ICategoryItemHandler<TCategory> _itemHandler;
    private readonly IEnumerable<CategoryStageOption<TLoadOptions>> _categoryStageLoadOptions;
    private readonly IEnumerable<ITreeItemLoadOptions> _stageTreeItemLoadOptions;
    private readonly IEnumerable<ITreeItemLoader<TTreeCategory>> _categoryStageTreeItemLoaders;
    private readonly SemaphoreSlim _handleSemaphore = new(ConcurrencyDegree, ConcurrencyDegree);

    public CategoryService(
        ILogger logger,
        string name,
        ILoaderService<LoadData<TLoadOptions>> loader,
        string sourceName,
        string url,
        IEnumerable<ITreeItemLoader<TTreeCategory>> categoryStageTreeItemLoaders,
        ICategoryItemHandler<TCategory> itemHandler,
        IEnumerable<CategoryStageOption<TLoadOptions>> categoryStageLoadOptions, 
        IEnumerable<ITreeItemLoadOptions> stageTreeItemLoadOptions)
         : base(logger, loader, url)
    {
        ArgumentException.ThrowIfNullOrEmpty(name, nameof(name));
        Name = name;        

        ArgumentException.ThrowIfNullOrEmpty(sourceName, nameof(sourceName));
        _sourceName = sourceName;

        ArgumentNullException.ThrowIfNull(itemHandler, nameof(itemHandler));
        _itemHandler = itemHandler;

        ArgumentNullException.ThrowIfNull(categoryStageLoadOptions, nameof(categoryStageLoadOptions));
        ArgumentNullException.ThrowIfNull(stageTreeItemLoadOptions, nameof(stageTreeItemLoadOptions));
        ArgumentNullException.ThrowIfNull(categoryStageTreeItemLoaders, nameof(categoryStageTreeItemLoaders));

        var stageLoaders = categoryStageTreeItemLoaders.ToArray();
        var stageCategoryOptions = categoryStageLoadOptions.ToArray();
        var stageTreeOptions = stageTreeItemLoadOptions.ToArray();

        if (stageLoaders.Length == 0)
            throw new ArgumentException("Collection cannot be empty.", nameof(categoryStageTreeItemLoaders));
        if (stageLoaders.Length != stageCategoryOptions.Length || stageLoaders.Length != stageTreeOptions.Length)
            throw new ArgumentException("Stage loaders, category stage options, and tree-item options must contain equal counts.");

        _categoryStageLoadOptions = stageCategoryOptions;
        _stageTreeItemLoadOptions = stageTreeOptions;
        _categoryStageTreeItemLoaders = stageLoaders;
    }

    protected override async Task ProcessAsync(CancellationToken stoppingToken)
    {
        await LoadCategoriesAsync(stoppingToken).ConfigureAwait(false);
    }

    protected async Task LoadCategoriesAsync(CancellationToken stoppingToken)
    {
        var nextStageParentCategories = new List<TTreeCategory>();
        var parentCategories = new List<TTreeCategory>();
        var visitedIds = new HashSet<int>();
        var pendingCategories = new List<TTreeCategory>();
        bool isFirstStage = true;
        int stageIndex = 0;

        var categoryLoadOptionsEnumerator = _categoryStageLoadOptions.GetEnumerator();
        var stageTreeItemsLoadOptionsEnumerator = _stageTreeItemLoadOptions.GetEnumerator();
        var categoryStageTreeItemLoadersEnumerator = _categoryStageTreeItemLoaders.GetEnumerator();

        try
        {
            while (categoryStageTreeItemLoadersEnumerator.MoveNext() && 
                   categoryLoadOptionsEnumerator.MoveNext() && 
                   stageTreeItemsLoadOptionsEnumerator.MoveNext())
            {
                stoppingToken.ThrowIfCancellationRequested();

                bool isLastStage = stageIndex == _categoryStageLoadOptions.Count() - 1;
                
                var stageTreeItemLoader = categoryStageTreeItemLoadersEnumerator.Current;
                var categoryStageLoadOptions = categoryLoadOptionsEnumerator.Current;        
                var stageTreeItemLoadOptions = stageTreeItemsLoadOptionsEnumerator.Current;            

                if (isFirstStage)
                {
                    isFirstStage = false;

                    var categoryLoadData = new LoadData<TLoadOptions>{ Options = categoryStageLoadOptions.LoadOptions };
                    
                    var (success, loadedCategories) = await LoadCategoryChildrenAsync(
                        categoryStageLoadOptions.UrlFormat,
                        categoryLoadData,
                        stageTreeItemLoader,
                        parentCategory: default,
                        stageTreeItemLoadOptions,
                        !categoryStageLoadOptions.IsTreeItem,
                        cancellationToken: stoppingToken).ConfigureAwait(false);

                    if (!success || loadedCategories.Count == 0)
                    {
                        Logger.LogInformation(ImportCategoryLogMessages.CategoriesWereNotLoaded, _sourceName, Host);
                        return;
                    }

                    nextStageParentCategories.AddRange(loadedCategories.Where(c => c.Children.Count == 0));
                    parentCategories.AddRange(loadedCategories.Where(c => c.ParentId is null));

                    foreach (var category in loadedCategories)
                        visitedIds.Add(category.Id);

                    foreach (var category in loadedCategories)
                    {
                        Logger.LogInformation(
                            ImportCategoryLogMessages.CategoryNameIdUrlForCatalogWasLoaded,
                            category.Name,
                            category.Id,
                            category.Url,
                            _sourceName);
                    }

                    var categoriesToHandle = loadedCategories.Where(c => c.Children.Count > 0 || isLastStage).ToList();
                    pendingCategories.RemoveAll(p => categoriesToHandle.Any(c => c.Id == p.Id));
                    pendingCategories.AddRange(loadedCategories.Where(c => !categoriesToHandle.Contains(c)));
                    await Task.WhenAll(categoriesToHandle.Select(c => HandleCategoryAsync(c, c.Url, stoppingToken))).ConfigureAwait(false);
                }
                else
                {
                    if (nextStageParentCategories.Count == 0 || string.IsNullOrEmpty(categoryStageLoadOptions.UrlFormat))
                        break;

                    var categoryLoadData = new LoadData<TLoadOptions>{ Options = categoryStageLoadOptions.LoadOptions };
                    
                    var loadedCategories = await LoadAllCategoriesChildrenAsync(
                        categoryStageLoadOptions.UrlFormat,
                        stageTreeItemLoader,
                        nextStageParentCategories,
                        categoryLoadData,
                        visitedIds,
                        stageTreeItemLoadOptions,
                        categoryStageLoadOptions.IsTreeItem,
                        stoppingToken : stoppingToken).ConfigureAwait(false);

                    foreach (var category in loadedCategories)
                        visitedIds.Add(category.Id);

                    foreach (var category in loadedCategories)
                    {
                        Logger.LogInformation(
                            ImportCategoryLogMessages.CategoryNameIdUrlForCatalogWasLoaded,
                            category.Name,
                            category.Id,
                            category.Url,
                            _sourceName);
                    }    

                    var categoriesToHandle = loadedCategories.Where(c => c.Children.Count > 0 || isLastStage).ToList();
                    pendingCategories.RemoveAll(p => categoriesToHandle.Any(c => c.Id == p.Id));
                    pendingCategories.AddRange(loadedCategories.Where(c => !categoriesToHandle.Contains(c)));
                    await Task.WhenAll(categoriesToHandle.Select(c => HandleCategoryAsync(c, c.Url, stoppingToken))).ConfigureAwait(false);

                    nextStageParentCategories = [.. loadedCategories.Where(c => c.Children.Count == 0)];
                }

                stageIndex++;
            }
        }
        finally
        {
            foreach (var parentCategory in parentCategories.OfType<IDisposable>())
            {
                parentCategory.Dispose();
            }
        }

        await Task.WhenAll(pendingCategories.Select(c => HandleCategoryAsync(c, c.Url, stoppingToken))).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<TTreeCategory>> LoadAllCategoriesChildrenAsync(
        string urlFormat,
        ITreeItemLoader<TTreeCategory> treeItemLoader,
        IEnumerable<TTreeCategory> parentCategories,
        LoadData<TLoadOptions>? categoryLoadData,
        HashSet<int> visitedIds,
        ITreeItemLoadOptions treeItemLoadOptions,
        bool isTreeItem = true,
        CancellationToken stoppingToken = default)
    {
        var currentCategories = new ConcurrentBag<TTreeCategory>();

        // Seed with parent IDs to avoid loading a leaf whose ID matches the requested parent
        foreach (var parentCategory in parentCategories)
            visitedIds.Add(parentCategory.Id);

        await Parallel.ForEachAsync(
            parentCategories,
            new ParallelOptions { CancellationToken = stoppingToken, MaxDegreeOfParallelism = ConcurrencyDegree },
            async (parentCategory, ct) =>
            {
                var url = string.Format(urlFormat, parentCategory.Id);
                var (success, loadedCategories) = await LoadCategoryChildrenAsync(
                    url,
                    categoryLoadData,
                    treeItemLoader,
                    parentCategory,
                    treeItemLoadOptions,
                    required: !isTreeItem,
                    cancellationToken: ct).ConfigureAwait(false);

                if (success)
                {
                    foreach (var category in loadedCategories)
                    {
                        lock (_visitedIdsLock)
                        {
                            if (visitedIds.Add(category.Id))
                                currentCategories.Add(category);
                        }
                    }
                }
            }).ConfigureAwait(false);

        if (isTreeItem && !currentCategories.IsEmpty)
        {
            var loadedNextParentCategories = currentCategories.Where(c => c.Children.Count == 0).ToList();
            if (loadedNextParentCategories.Count > 0)
            {
                var loadedCategories = await LoadAllCategoriesChildrenAsync(
                    urlFormat,
                    treeItemLoader,
                    loadedNextParentCategories,
                    categoryLoadData,
                    visitedIds,
                    treeItemLoadOptions,
                    stoppingToken : stoppingToken).ConfigureAwait(false);

                foreach (var category in loadedCategories)
                    currentCategories.Add(category);
            }
        }

        return [.. currentCategories];
    }

    private async Task<(bool success, IReadOnlyList<TTreeCategory> result)> LoadCategoryChildrenAsync(
        string url,
        LoadData<TLoadOptions>? categoryLoadData,
        ITreeItemLoader<TTreeCategory> treeItemLoader,
        TTreeCategory? parentCategory,
        ITreeItemLoadOptions treeItemLoadOptions,
        bool required = true,
        CancellationToken cancellationToken = default)
    {
        var (success, stream) = await TryLoadFromUrlAsync(url, categoryLoadData, cancellationToken).ConfigureAwait(false);

        if (!success || stream is null)
        {
            if (required)
                Logger.LogInformation(ImportCategoryLogMessages.CategoryWasNotLoaded, url);

            return (false, []);
        }

        try
        {
            await using (stream.ConfigureAwait(false))
            {
                var loadedCategories = await treeItemLoader.LoadAsync(parentCategory, 
                stream, 
                treeItemLoadOptions,
                cancellationToken).ConfigureAwait(false);

                if (required && (loadedCategories == null || !loadedCategories.Any()))
                {
                    if (parentCategory == null)
                        Logger.LogWarning(ImportCategoryLogMessages.ChildrenListForRootCategoryIsEmpty);
                    else
                        Logger.LogWarning(ImportCategoryLogMessages.ChildrenListForCategoryNameIdUrlIsEmpty,
                         parentCategory.Name, parentCategory.Id, parentCategory.Url);
                }

                return (true, loadedCategories as IReadOnlyList<TTreeCategory> ?? [.. loadedCategories]);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            Logger.LogError(e, ImportCategoryLogMessages.CategoryForUrlWereNotLoaded, url);
            return (false, []);
        }
    }

    private async Task HandleCategoryAsync(TTreeCategory category, string url, CancellationToken cancellationToken)
    {
        await _handleSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var resultStatus = await _itemHandler.HandleItem(
                new ImportCategory(ToCategory(category), url, _sourceName, Host) { IsParent = category.Children.Count > 0 },
                cancellationToken).ConfigureAwait(false);

            Logger.LogInformation(
                ImportCategoryLogMessages.CategoryNameIdUrlForCatalogWasHandled,
                category.Name,
                category.Id,
                category.Url,
                _sourceName,
                resultStatus);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, ImportCategoryLogMessages.CategoryNameIdUrlHandlingError, 
              category.Name, category.Id, category.Url, ex.Message);
            throw;
        }
        finally
        {
            _handleSemaphore.Release();
        }
    }

    protected virtual TCategory ToCategory(TTreeCategory source)
    {
        return new TCategory
        {
            ItemId = source.Id,
            ParentItemId = source.ItemParent?.Id,
            Name = source.Name,
            ParentName = source.ItemParent?.Name,
            Url = source.Url,
            ParentItemUrl = source.ItemParent?.Url
        };
    }

    protected override void Dispose()
    {
        _handleSemaphore.Dispose();
        base.Dispose();
    }
}