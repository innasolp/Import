using Import.Catalog.Category.Interfaces;
using Import.Interfaces;
using Import.Service.Test.Infrastructure;
using Import.TreeItem;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit.Abstractions;
using Cat = global::Import.Catalog.Category.Interfaces.Category;

namespace Import.Catalog.Category.Service.Test;

public class ImportCategoryServiceTest : ImportServiceExecutionTest<LoadData<object>, CategoryTimerServiceTest, ILogger<CategoryTimerServiceTest>>
{
    private readonly Mock<ICategoryCatalogModel> _categoryCatalogModelMock = new();

    private readonly int _secondsInterval = 1;

    private readonly Mock<ITreeItemLoader<TestCategory>>[] _categoryLoadersMock = [new Mock<ITreeItemLoader<TestCategory>>()];

    private readonly Mock<ITreeItemLoader<TestCategory>> _categoryLoaderMock = new();

    private readonly Mock<ICategoryItemHandler<Cat>> _categoryItemHandlerMock = new();

    readonly CategoryStageOption<object> _categoryStageOption = new() { IsTreeItem = true, LoadOptions = new object(), UrlFormat = string.Empty};

    private readonly Mock<ITreeItemLoadOptions> _treeItemLoadOptionsMock = new();

    public ImportCategoryServiceTest(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _categoryCatalogModelMock.Setup(s => s.CategorySourceUrl).Returns(Guid.NewGuid().ToString());
        _categoryCatalogModelMock.Setup(s => s.SourceName).Returns(Guid.NewGuid().ToString());
        _categoryCatalogModelMock.Setup(s => s.SourceUrl).Returns(Guid.NewGuid().ToString());
        _categoryCatalogModelMock.Setup(s => s.Name).Returns(Guid.NewGuid().ToString());
        _categoryLoadersMock = [_categoryLoaderMock];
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

    [Fact]
    public async Task ShouldLogImportWasStoppedWithErrorWhenLoaderNotExecuted()
    {
        LoaderMock.Reset();
        await ShouldLogImportWasStoppedWithErrorWhenLoaderNotExecutedAsync(3000);
    }

    [Fact]
    public async Task ShouldLogServiceStartedWhenLoaderExecutesSuccessfully()
    {
        LoaderMock.Reset();

        var requestData = new { id = 2 };
        var category = Helper.CreateCategoryWithChildren();
        LoaderMock.SetupLoadItem(_categoryCatalogModelMock.Object.CategorySourceUrl, category);

        var categoryStream = await TestExtensions.LoadItemAsync(category, CancellationToken.None);

        LoaderMock.Setup(w =>
           w.Load(_categoryCatalogModelMock.Object.CategorySourceUrl,
           It.IsAny<LoadData<object>>(),
           It.IsAny<CancellationToken>()))
           .ReturnsAsync(categoryStream);

        _categoryLoaderMock.Setup(s => s.LoadAsync(null,
                    It.Is<Stream>(s => s == categoryStream),
                    It.IsAny<ITreeItemLoadOptions>(),
                    It.IsAny<CancellationToken>())).
           ReturnsAsync([category]);

        await ShouldLogServiceStartedWhenLoaderExecutesSuccessfullyAsync(1000);
    }

    [Fact]
    public async Task ShouldLogImportStoppedWhenCancellationRequested()
    {
        LoaderMock.Reset();

        var requestData = new { id = 2 };
        var category = Helper.CreateCategoryWithChildren();
        LoaderMock.SetupLoadItem(_categoryCatalogModelMock.Object.CategorySourceUrl, category);

        var categoryStream = await TestExtensions.LoadItemAsync(category, CancellationToken.None);

        _categoryLoaderMock.Setup(s => s.LoadAsync(null,
                    It.Is<Stream>(s => s == categoryStream),
                    It.IsAny<ITreeItemLoadOptions>(),
                    It.IsAny<CancellationToken>())).
            ReturnsAsync([category]);

        await ShouldLogImportStoppedWhenCancellationRequestedAsync(500);
    }

    [Fact]
    public async Task ShouldLogResettingErrorIfLoaderServiceNeedsReseting()
    {
        LoaderMock.Reset();

        await ShouldLogResettingErrorIfLoaderServiceNeedsResettingAsync(15000);
    }

    [Fact]
    public async Task ShouldLogServiceFailedErrorWhenUnhandledExceptionThrown()
    {
        LoaderMock.Reset();

        await ShouldLogServiceFailedErrorWhenUnhandledExceptionThrownAsync(1000);
    }

    [Fact]
    public async Task ShouldLogWarningAboutRetryAndLogSuccessAfterRetry()
    {
        LoaderMock.Reset();

        await ShouldLogWarningAboutRetryAndLogSuccessAfterRetryAsync(2000, TimeSpan.FromMilliseconds(1000));
    }
}