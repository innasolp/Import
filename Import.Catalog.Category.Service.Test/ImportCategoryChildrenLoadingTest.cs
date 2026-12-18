using Import.Catalog.Category.Interfaces;
using Import.Interfaces;
using Import.Service.Test.Infrastructure;
using Import.TreeItem;
using Microsoft.Extensions.Logging;
using Moq;
using System.Resources;
using Xunit.Abstractions;
using Cat = global::Import.Catalog.Category.Interfaces.Category;

namespace Import.Catalog.Category.Service.Test;

/// <summary>
/// Verifies the log messages that occur when loading category children
/// (the second and subsequent stages, where the parent category is known).
/// </summary>
public class ImportCategoryChildrenLoadingTest
    : ImportServiceTest<LoadData<object>, CategoryTimerServiceTest, ILogger<CategoryTimerServiceTest>>
{
    private const int SecondsInterval = 30;

    private readonly Mock<ICategoryCatalogModel> _categoryCatalogModelMock = new();
    private readonly Mock<ICategoryItemHandler<Cat>> _categoryItemHandlerMock = new();
    private readonly Mock<ITreeItemLoader<TestCategory>> _firstStageLoaderMock = new();
    private readonly Mock<ITreeItemLoader<TestCategory>> _secondStageLoaderMock = new();
    private readonly Mock<ITreeItemLoadOptions> _firstStageLoadOptionsMock = new();
    private readonly Mock<ITreeItemLoadOptions> _secondStageLoadOptionsMock = new();

    private readonly string _categorySourceUrl = Guid.NewGuid().ToString();
    private readonly string _childrenUrlFormat = $"http://children/{{0}}/{Guid.NewGuid()}";

    protected ResourceManager ImportCategoriesResourceManager { get; }

    public ImportCategoryChildrenLoadingTest(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        ImportCategoriesResourceManager = new ResourceManager("Import.Catalog.Category.Service.ImportCategoryLogMessages",
                               typeof(CategoryService<LoadData<object>, TestCategory, Cat>).Assembly);

        _categoryCatalogModelMock.Setup(s => s.CategorySourceUrl).Returns(_categorySourceUrl);
        _categoryCatalogModelMock.Setup(s => s.Name).Returns(Guid.NewGuid().ToString());
        _categoryCatalogModelMock.Setup(s => s.SourceName).Returns(Guid.NewGuid().ToString());
        _categoryCatalogModelMock.Setup(s => s.SourceUrl).Returns(Guid.NewGuid().ToString());
    }

    protected override CategoryTimerServiceTest CreateService(string name)
    {
        var firstStageOption = new CategoryStageOption<object>
        {
            IsTreeItem = true,
            LoadOptions = new object(),
            UrlFormat = _categorySourceUrl
        };

        // IsTreeItem = false -> required == true, so an empty children list is logged.
        var secondStageOption = new CategoryStageOption<object>
        {
            IsTreeItem = false,
            LoadOptions = new object(),
            UrlFormat = _childrenUrlFormat
        };

        return new CategoryTimerServiceTest(LoggerMock.Object,
            name,
            LoaderMock.Object,
            _categoryCatalogModelMock.Object,
            [_firstStageLoaderMock.Object, _secondStageLoaderMock.Object],
            _categoryItemHandlerMock.Object,
            [firstStageOption, secondStageOption],
            [_firstStageLoadOptionsMock.Object, _secondStageLoadOptionsMock.Object],
            SecondsInterval);
    }

    private async Task ExecuteServiceAsync(string name, int executionDuration)
    {
        var service = CreateService(name);

        using var tokenSource = new CancellationTokenSource();
        tokenSource.CancelAfter(executionDuration);

        await service.Start(tokenSource.Token);
    }

    [Fact]
    public async Task LogWarningChildrenListForCategoryNameIdUrlIsEmptyWhenChildrenListEmpty()
    {
        LoaderMock.Reset();
        LoaderMock.SetupStartSuccess();
        LoaderMock.Setup(s => s.Name).Returns($"{Guid.NewGuid()}");

        // The first stage returns a category without children, so it becomes a parent for the second stage.
        var parent = new TestCategory { Id = 101, Name = "Parent", Url = "http://parent" };

        var firstStageStream = await TestExtensions.LoadItemAsync(parent, CancellationToken.None);
        LoaderMock.Setup(w => w.Load(_categorySourceUrl, It.IsAny<LoadData<object>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(firstStageStream);

        _firstStageLoaderMock
            .Setup(s => s.LoadAsync(null, It.Is<Stream>(s => s == firstStageStream), It.IsAny<ITreeItemLoadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([parent]);

        // The second stage requests the parent's children and receives an empty list.
        var childrenUrl = string.Format(_childrenUrlFormat, parent.Id);
        var secondStageStream = await TestExtensions.LoadItemAsync(Helper.CreateCategory(), CancellationToken.None);
        LoaderMock.Setup(w => w.Load(childrenUrl, It.IsAny<LoadData<object>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(secondStageStream);

        _secondStageLoaderMock
            .Setup(s => s.LoadAsync(parent, It.IsAny<Stream>(), It.IsAny<ITreeItemLoadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<TestCategory>());

        _categoryItemHandlerMock
            .Setup(h => h.HandleItem(It.IsAny<IImportCategory<Cat>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ResultStatus.Success);

        var name = Guid.NewGuid().ToString();

        await ExecuteServiceAsync(name, 1000);

        LoggerMock.VerifyWarning(ImportCategoriesResourceManager.GetString("ChildrenListForCategoryNameIdUrlIsEmpty"),
            parent.Name, parent.Id, parent.Url);
    }
}
