using System.Collections.Concurrent;
using Import.Catalog.Category.Interfaces;
using Import.Interfaces;
using Import.Service.Test.Infrastructure;
using Import.TreeItem;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit.Abstractions;
using Cat = global::Import.Catalog.Category.Interfaces.Category;

namespace Import.Catalog.Category.Service.Test;

/// <summary>
/// Verifies that <see cref="ICategoryItemHandler{TCategory}.HandleItem"/> is called
/// only for those treeItems that have <c>Children.Count > 0</c> while loading is in progress,
/// and that after loading completes <c>HandleItem</c> is called for all loaded categories.
/// </summary>
public class ImportCategoryServiceHandleItemTest
    : ImportServiceTest<LoadData<object>, CategoryTimerServiceTest, ILogger<CategoryTimerServiceTest>>
{
    private const int ExecutionDurationInMilliseconds = 2000;
    private const int TimerSecondsInterval = 30;

    private readonly Mock<ICategoryCatalogModel> _categoryCatalogModelMock = new();
    private readonly Mock<ICategoryItemHandler<Cat>> _categoryItemHandlerMock = new();
    private readonly Mock<ITreeItemLoader<TestCategory>> _firstStageLoaderMock = new();
    private readonly Mock<ITreeItemLoader<TestCategory>> _secondStageLoaderMock = new();
    private readonly Mock<ITreeItemLoadOptions> _firstStageLoadOptionsMock = new();
    private readonly Mock<ITreeItemLoadOptions> _secondStageLoadOptionsMock = new();

    private readonly string _categorySourceUrl = Guid.NewGuid().ToString();
    private readonly string _childrenUrlFormat = $"http://children/{{0}}/{Guid.NewGuid()}";

    public ImportCategoryServiceHandleItemTest(ITestOutputHelper outputHelper) : base(outputHelper)
    {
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

        var secondStageOption = new CategoryStageOption<object>
        {
            IsTreeItem = true,
            LoadOptions = new object(),
            UrlFormat = _childrenUrlFormat
        };

        return new CategoryTimerServiceTest(
            LoggerMock.Object,
            name,
            LoaderMock.Object,
            _categoryCatalogModelMock.Object,
            [_firstStageLoaderMock.Object, _secondStageLoaderMock.Object],
            _categoryItemHandlerMock.Object,
            [firstStageOption, secondStageOption],
            [_firstStageLoadOptionsMock.Object, _secondStageLoadOptionsMock.Object],
            TimerSecondsInterval);
    }

    [Fact]
    public async Task HandleItemIsCalledOnlyForCategoriesWithChildrenDuringLoadingAndForAllLoadedCategoriesAfterwards()
    {
        LoaderMock.Reset();
        LoaderMock.SetupStartSuccess();
        LoaderMock.Setup(s => s.Name).Returns(Guid.NewGuid().ToString());

        // Parent category (Children.Count > 0) and leaf category (Children.Count == 0).
        var parent = new TestCategory { Id = 101, Name = "Parent", Url = "http://parent" };
        var child = new TestCategory
        {
            Id = 102,
            Name = "Child",
            Url = "http://child",
            ParentId = parent.Id,
            ItemParent = parent
        };
        parent.Children = [child];
        parent.ChildrenIds = [child.Id];

        var leaf = new TestCategory { Id = 201, Name = "Leaf", Url = "http://leaf" };

        // The first stage loads categories from the source: one with children, one without children.
        var firstStageStream = await TestExtensions.LoadItemAsync(parent, CancellationToken.None);
        LoaderMock
            .Setup(w => w.Load(_categorySourceUrl, It.IsAny<LoadData<object>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(firstStageStream);

        _firstStageLoaderMock
            .Setup(s => s.LoadAsync(null, firstStageStream, It.IsAny<ITreeItemLoadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([parent, leaf]);

        // The second stage loads children of the leaf categories; the leaf has no children.
        var secondStageStarted = false;
        var leafChildrenUrl = string.Format(_childrenUrlFormat, leaf.Id);
        LoaderMock
            .Setup(w => w.Load(leafChildrenUrl, It.IsAny<LoadData<object>?>(), It.IsAny<CancellationToken>()))
            .Returns((string url, LoadData<object>? data, CancellationToken token) =>
            {
                secondStageStarted = true;
                return Task.FromResult<Stream>(new MemoryStream());
            });

        _secondStageLoaderMock
            .Setup(s => s.LoadAsync(leaf, It.IsAny<Stream>(), It.IsAny<ITreeItemLoadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<TestCategory>());

        // Record for which categories and when HandleItem was called.
        var handled = new ConcurrentDictionary<int, (bool AfterSecondStageStarted, bool IsParent)>();
        _categoryItemHandlerMock
            .Setup(h => h.HandleItem(It.IsAny<IImportCategory<Cat>>(), It.IsAny<CancellationToken>()))
            .Returns((IImportCategory<Cat> item, CancellationToken token) =>
            {
                handled[item.Category.ItemId] = (secondStageStarted, item.IsParent);
                return Task.FromResult(ResultStatus.Success);
            });

        var service = CreateService(Guid.NewGuid().ToString());

        using var tokenSource = new CancellationTokenSource();
        tokenSource.CancelAfter(ExecutionDurationInMilliseconds);

        await service.Start(tokenSource.Token);

        // HandleItem is called exactly once for every loaded category.
        _categoryItemHandlerMock.Verify(
            h => h.HandleItem(It.Is<IImportCategory<Cat>>(i => i.Category.ItemId == parent.Id), It.IsAny<CancellationToken>()),
            Times.Once);
        _categoryItemHandlerMock.Verify(
            h => h.HandleItem(It.Is<IImportCategory<Cat>>(i => i.Category.ItemId == leaf.Id), It.IsAny<CancellationToken>()),
            Times.Once);

        Assert.Equal(2, handled.Count);

        // While loading is in progress (before the next stage starts) HandleItem is called only for categories with children.
        var handledWhileLoading = handled.Where(kv => !kv.Value.AfterSecondStageStarted).Select(kv => kv.Key).ToArray();
        Assert.Equal(new[] { parent.Id }, handledWhileLoading);

        // A category with children is handled during loading and marked as a parent.
        Assert.False(handled[parent.Id].AfterSecondStageStarted);
        Assert.True(handled[parent.Id].IsParent);

        // A leaf without children is deferred and handled after loading completes, not being a parent.
        Assert.True(handled[leaf.Id].AfterSecondStageStarted);
        Assert.False(handled[leaf.Id].IsParent);
    }
}
