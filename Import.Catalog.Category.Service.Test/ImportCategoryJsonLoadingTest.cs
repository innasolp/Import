using Import.Catalog.Category.Interfaces;
using Import.Interfaces;
using Import.Interfaces.Exceptions;
using Import.Service.Test.Infrastructure;
using Import.TreeItem;
using Microsoft.Extensions.Logging;
using Moq;
using System.Resources;
using Xunit.Abstractions;
using Cat = global::Import.Catalog.Category.Interfaces.Category;

namespace Import.Catalog.Category.Service.Test;

public class ImportCategoryJsonLoadingTest : ImportServiceTest<LoadData<object>, CategoryTimerServiceTest, ILogger<CategoryTimerServiceTest>>
{
    private readonly Mock<ICategoryCatalogModel> _categoryCatalogModelMock = new();

    private readonly int _secondsInterval = 30;

    private readonly Mock<ICategoryItemHandler<Cat>> _categoryItemHandlerMock = new();

    private readonly Mock<ITreeItemLoader<TestCategory>> _categoryLoaderMock = new();

    private readonly Mock<ITreeItemLoader<TestCategory>>[] _categoryLoadersMock;

    private readonly CategoryStageOption<object> _categoryStageOption;

    private readonly Mock<ITreeItemLoadOptions> _treeItemLoadOptionsMock = new();

    private readonly string _categorySourceUrl = Guid.NewGuid().ToString();

    protected ResourceManager ImportCategoriesResourceManager { get; }

    public ImportCategoryJsonLoadingTest(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _categoryLoadersMock = [_categoryLoaderMock];

        ImportCategoriesResourceManager = new ResourceManager("Import.Catalog.Category.Service.ImportCategoryLogMessages",
                               typeof(CategoryService< LoadData<object>, TestCategory, Cat>).Assembly);

        _categoryCatalogModelMock.Setup(s => s.CategorySourceUrl).Returns(_categorySourceUrl);
        _categoryCatalogModelMock.Setup(s => s.Name).Returns(Guid.NewGuid().ToString());
        _categoryCatalogModelMock.Setup(s => s.SourceName).Returns(Guid.NewGuid().ToString());
        _categoryCatalogModelMock.Setup(s => s.SourceUrl).Returns(Guid.NewGuid().ToString());

        _categoryStageOption = new CategoryStageOption<object>{ IsTreeItem = true,
         LoadOptions = new object(), 
        UrlFormat = _categorySourceUrl};
    }

    protected override CategoryTimerServiceTest CreateService(string name)
    {
        return new CategoryTimerServiceTest(LoggerMock.Object,
            name,
            LoaderMock.Object,
            _categoryCatalogModelMock.Object,
            _categoryLoadersMock.Select(m => m.Object),
            _categoryItemHandlerMock.Object,
            [_categoryStageOption],
            [_treeItemLoadOptionsMock.Object],
            _secondsInterval
            );
    }

    private async Task ExecuteServiceAsync(string name, int executionDuration)
    {
        var service = CreateService(name);

        var tokenSource = new CancellationTokenSource();
        tokenSource.CancelAfter(executionDuration);

        await service.Start(tokenSource.Token);
    }

    [Fact]
    public async Task LogInfoSuccessWhenCategoriesLoaded()
    {
        LoaderMock.Reset();
        LoaderMock.SetupStartSuccess();
        LoaderMock.Setup(s => s.Name).Returns($"{Guid.NewGuid()}");

        var category = Helper.CreateCategoryWithChildren();

        var categoryStream = await TestExtensions.LoadItemAsync(category, CancellationToken.None);

        var loadAutoResetEvent = new AutoResetEvent(true);
        LoaderMock.Setup(w =>
           w.Load(_categoryCatalogModelMock.Object.CategorySourceUrl,
           It.IsAny<LoadData<object>?>(),
           It.IsAny<CancellationToken>()))
           .Returns((string url, LoadData<object>? data, CancellationToken cancellationToken) =>
           {
               loadAutoResetEvent.Set();
               return Task.FromResult(categoryStream);
           });

        var name = Guid.NewGuid().ToString();

        _categoryLoaderMock.Setup(s => s.LoadAsync(null,
                It.Is<Stream>(s => s == categoryStream),
                It.IsAny<ITreeItemLoadOptions>(),
                It.IsAny<CancellationToken>())).
            ReturnsAsync([category]);

        await ExecuteServiceAsync(name, 1000);

        LoggerMock.VerifyInfo(ImportCategoriesResourceManager.GetString("CategoryNameIdUrlForCatalogWasLoaded"),
            category.Name, category.Id, category.Url, _categoryCatalogModelMock.Object.SourceName);
    }

    [Fact]
    public async Task LogErrorWhenJsonLoadFromCategorySourceUrlFailed()
    {
        LoaderMock.Reset();
        LoaderMock.SetupStartSuccess();
        LoaderMock.Setup(s => s.Name).Returns($"{Guid.NewGuid()}");

        var exception = new NoActionLoaderServiceException("Json loading failed");
        var requestData = new { id = 10 };
        LoaderMock.Setup(w =>
            w.Load(It.Is<string>(url => url == _categoryCatalogModelMock.Object.CategorySourceUrl),
            It.IsAny<LoadData<object>>(),
            It.IsAny<CancellationToken>()))
            .Throws(exception);

        var name = Guid.NewGuid().ToString();

        await ExecuteServiceAsync(name, 1000);

        LoggerMock.VerifyInfo(ImportCategoriesResourceManager.GetString("CategoriesWereNotLoaded"),
            _categoryCatalogModelMock.Object.SourceName, _categoryCatalogModelMock.Object.SourceUrl);
    }

    [Fact]
    public async Task LogInfoCategoryWasNotLoadedWhenCategoriesUrlLoadFailed()
    {
        LoaderMock.Reset();
        LoaderMock.SetupStartSuccess();
        LoaderMock.Setup(s => s.Name).Returns($"{Guid.NewGuid()}");

        // required == true so that CategoryWasNotLoaded is logged when loading fails.
        _categoryStageOption.IsTreeItem = false;

        LoaderMock.Setup(w =>
            w.Load(_categorySourceUrl,
            It.IsAny<LoadData<object>?>(),
            It.IsAny<CancellationToken>()))
            .Throws(new NoActionLoaderServiceException("Category loading failed"));

        var name = Guid.NewGuid().ToString();

        await ExecuteServiceAsync(name, 1000);

        LoggerMock.VerifyInfo(ImportCategoriesResourceManager.GetString("CategoryWasNotLoaded"), _categorySourceUrl);
        LoggerMock.VerifyInfo(ImportCategoriesResourceManager.GetString("CategoriesWereNotLoaded"),
            _categoryCatalogModelMock.Object.SourceName, _categoryCatalogModelMock.Object.SourceUrl);
    }

    [Fact]
    public async Task LogErrorCategoryForUrlWereNotLoadedWhenCategoryParsingFailed()
    {
        LoaderMock.Reset();
        LoaderMock.SetupStartSuccess();
        LoaderMock.Setup(s => s.Name).Returns($"{Guid.NewGuid()}");

        var categoryStream = await TestExtensions.LoadItemAsync(Helper.CreateCategory(), CancellationToken.None);
        LoaderMock.Setup(w =>
            w.Load(_categorySourceUrl,
            It.IsAny<LoadData<object>?>(),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(categoryStream);

        var exception = new InvalidOperationException("Category parsing failed");
        _categoryLoaderMock.Setup(s => s.LoadAsync(null,
                It.Is<Stream>(s => s == categoryStream),
                It.IsAny<ITreeItemLoadOptions>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(exception);

        var name = Guid.NewGuid().ToString();

        await ExecuteServiceAsync(name, 1000);

        LoggerMock.VerifyError(exception, ImportCategoriesResourceManager.GetString("CategoryForUrlWereNotLoaded"),
            _categorySourceUrl);
        LoggerMock.VerifyInfo(ImportCategoriesResourceManager.GetString("CategoriesWereNotLoaded"),
            _categoryCatalogModelMock.Object.SourceName, _categoryCatalogModelMock.Object.SourceUrl);
    }

    [Fact]
    public async Task LogWarningChildrenListForRootCategoryIsEmptyWhenNoCategoriesLoaded()
    {
        LoaderMock.Reset();
        LoaderMock.SetupStartSuccess();
        LoaderMock.Setup(s => s.Name).Returns($"{Guid.NewGuid()}");

        // required == true and parentCategory == null (first stage), so a warning is logged for the root.
        _categoryStageOption.IsTreeItem = false;

        var categoryStream = await TestExtensions.LoadItemAsync(Helper.CreateCategory(), CancellationToken.None);
        LoaderMock.Setup(w =>
            w.Load(_categorySourceUrl,
            It.IsAny<LoadData<object>?>(),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(categoryStream);

        _categoryLoaderMock.Setup(s => s.LoadAsync(null,
                It.Is<Stream>(s => s == categoryStream),
                It.IsAny<ITreeItemLoadOptions>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<TestCategory>());

        var name = Guid.NewGuid().ToString();

        await ExecuteServiceAsync(name, 1000);

        LoggerMock.VerifyWarning(ImportCategoriesResourceManager.GetString("ChildrenListForRootCategoryIsEmpty"));
        LoggerMock.VerifyInfo(ImportCategoriesResourceManager.GetString("CategoriesWereNotLoaded"),
            _categoryCatalogModelMock.Object.SourceName, _categoryCatalogModelMock.Object.SourceUrl);
    }
}