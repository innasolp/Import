using System.Text.Json;
using System.Text.Json.Nodes;
using Import.Catalog.Category.Interfaces;
using Import.Factory.Interfaces;
using Import.Interfaces;
using Import.Settings.Interfaces;
using Import.Settings.Json;
using Import.TreeItem;
using Microsoft.Extensions.Logging;
using Moq;
using Cat = global::Import.Catalog.Category.Interfaces.Category;

namespace Import.Catalog.Category.Service.Factory.Test;

public class CategoryServiceFactoryTest
{
    private static Mock<ITreeItemLoader<TestCategory>> CreateTreeItemLoaderMock()
    {
        var mock = new Mock<ITreeItemLoader<TestCategory>>();
        mock.Setup(m => m.LoadAsync(It.IsAny<TestCategory>(), It.IsAny<Stream>(), It.IsAny<ITreeItemLoadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<TestCategory>());
        return mock;
    }

    private class TestTreeItemLoaderFactory : ITreeItemLoaderFactory<TestCategory>
    {
        private readonly Mock<ITreeItemLoader<TestCategory>> _mock = CreateTreeItemLoaderMock();
        public ITreeItemLoader<TestCategory> CreateTreeItemLoader() => _mock.Object;
    }

    private class TestTreeItemLoaderJsonFactory : IJsonFactory<ITreeItemLoader<TestCategory>>
    {
        private readonly Mock<ITreeItemLoader<TestCategory>> _mock = CreateTreeItemLoaderMock();
        public ITreeItemLoader<TestCategory> Create(JsonObject jsonObject) => _mock.Object;
    }

    private class TestLoadOptionsFactory : IJsonFactory<ITreeItemLoadOptions>
    {
        private readonly Mock<ITreeItemLoadOptions> _mock = new();
        public ITreeItemLoadOptions Create(JsonObject jsonObject) => _mock.Object;
    }

    private class TestJsonTreeItemLoaderFactory : IJsonFactory<ITreeItemLoader<TestCategory>>
    {
        private readonly Mock<ITreeItemLoader<TestCategory>> _mock = CreateTreeItemLoaderMock();
        public ITreeItemLoader<TestCategory> Create(JsonObject jsonObject) => _mock.Object;
    }

    private class TestSecondLoadOptionsFactory : IJsonFactory<ITreeItemLoadOptions>
    {
        private readonly Mock<ITreeItemLoadOptions> _mock = new();
        public ITreeItemLoadOptions Create(JsonObject jsonObject) => _mock.Object;
    }

    private static List<ITreeItemLoaderFactory<TestCategory>> CreateTreeItemLoadFactories() =>
        [new TestTreeItemLoaderFactory()];

    private static List<IJsonFactory<ITreeItemLoader<TestCategory>>> CreateTreeItemLoaderJsonFactories() =>
        [new TestTreeItemLoaderJsonFactory(), new TestJsonTreeItemLoaderFactory()];

    private static List<IJsonFactory<ITreeItemLoadOptions>> CreateTreeItemLoadOptionsFactories() =>
        [new TestLoadOptionsFactory(), new TestSecondLoadOptionsFactory()];

    private static (IImportSettings, IImportSettingsProvider) CreateImportSettingsMock()
    {
        var importSettingsMock = new Mock<IImportSettings>();
        var importSettingsProviderMock = new Mock<IImportSettingsProvider>();
        string categorySourceUrl = "http://TestSource";
        importSettingsProviderMock.Setup(x => x.TryGetString(importSettingsMock.Object, It.Is<string>(s => s == "CategorySourceUrl"), out categorySourceUrl))
            .Returns(true);

        var loadStageSettings = new LoadStageSettings[]
        {
            new()
            {
                ItemLoaderTypeName = "TestTreeItemLoader",
                ItemOptionTypeName = "TestLoadOptions",
                ItemOptionsJson = [],
                LoaderOptionsJson = [],
                LoadDataJson = [],
            },
        };

        importSettingsProviderMock.Setup(x => x.TryGetService<LoadStageSettings[]>(importSettingsMock.Object, It.Is<string>(s => s == "LoadStages"), out loadStageSettings))
            .Returns(true);

        IServiceSettings loaderServiceSettings = new ServiceSettings
        {
            ImplementationTypeName = "TestLoaderService2"
        };
        importSettingsProviderMock.Setup(x => x.TryGetServiceSettings(importSettingsMock.Object, It.Is<string>(s => s == "Loader"), out loaderServiceSettings))
            .Returns(true);

        IServiceSettings categoryItemHandlerSettings = new ServiceSettings
        {
            ImplementationTypeName = "TestCategoryItemHandler2"
        };
        importSettingsProviderMock.Setup(x => x.TryGetServiceSettings(importSettingsMock.Object, It.Is<string>(s => s == "CategoryItemHandler"), out categoryItemHandlerSettings))
            .Returns(true);

        return (importSettingsMock.Object, importSettingsProviderMock.Object);
    }

    [Fact]
    public void TestCreateCategoryServiceWithMultipleTreeLoadStagesSuccessWhenSettingsAreValid()
    {
        var treeItemLoadFactories = CreateTreeItemLoadFactories();

        var loaderServiceFactories = new List<ILoaderServiceFactory<LoadData<object>>>
        {
            new TestLoaderService1Factory(),
            new TestLoaderService2Factory(),
        };

        var categoryItemHandlerFactories = new List<IFactory<ICategoryItemHandler<Cat>>>
        {
            new TestCategoryItemHandler1Factory<Cat>(),
            new TestCategoryItemHandler2Factory<Cat>(),
        };

        var serviceFactory = new TestCategoryServiceFactoryWithCapture<object, TestCategory, Cat>(
            new Mock<ILogger<TestCategoryService<object, TestCategory, Cat>>>().Object,
            loaderServiceFactories,
            treeItemLoadFactories,
            CreateTreeItemLoaderJsonFactories(),
            CreateTreeItemLoadOptionsFactories(),
            categoryItemHandlerFactories,
            new Mock<IImportServiceLogFactory>().Object);

        var importSourceMock = new Mock<IImportSource>();
        importSourceMock.Setup(x => x.Name).Returns("TestSource");
        importSourceMock.Setup(x => x.Url).Returns("http://TestSource");

        var importSettingsMock = new Mock<IImportSettings>();
        var importSettingsProviderMock = new Mock<IImportSettingsProvider>();

        var loadStageSettings = new LoadStageSettings[]
        {
            new()
            {
                ItemLoaderTypeName = "TestTreeItemLoader",
                ItemOptionTypeName = "TestLoadOptions",
                ItemOptionsJson = new JsonObject { ["FirstNodePath"] = JsonValue.Create("first") },
                LoaderOptionsJson = new JsonObject { ["MatchType"] = JsonValue.Create("Like") },
                LoadDataJson = (JsonObject)JsonObject.Parse(JsonSerializer.Serialize(new { UrlFormat = "http://test1", IsTreeItem = true, LoadOptions = new { Id = 1 } }))!,
            },
            new()
            {
                ItemLoaderTypeName = "TestJsonTreeItemLoader",
                ItemOptionTypeName = "TestSecondLoadOptions",
                ItemOptionsJson = new JsonObject { ["FirstNodePath"] = JsonValue.Create("second") },
                LoaderOptionsJson = new JsonObject { ["MatchType"] = JsonValue.Create("Exact") },
                LoadDataJson = (JsonObject)JsonObject.Parse(JsonSerializer.Serialize(new { UrlFormat = "http://test2", IsTreeItem = false, LoadOptions = new { Id = 2 } }))!,
            },
        };

        importSettingsProviderMock.Setup(x => x.TryGetService<LoadStageSettings[]>(importSettingsMock.Object, It.Is<string>(s => s == "LoadStages"), out loadStageSettings))
            .Returns(true);

        IServiceSettings loaderServiceSettings = new ServiceSettings
        {
            ImplementationTypeName = "TestLoaderService2"
        };
        importSettingsProviderMock.Setup(x => x.TryGetServiceSettings(importSettingsMock.Object, It.Is<string>(s => s == "Loader"), out loaderServiceSettings))
            .Returns(true);

        IServiceSettings categoryItemHandlerSettings = new ServiceSettings
        {
            ImplementationTypeName = "TestCategoryItemHandler2"
        };
        importSettingsProviderMock.Setup(x => x.TryGetServiceSettings(importSettingsMock.Object, It.Is<string>(s => s == "CategoryItemHandler"), out categoryItemHandlerSettings))
            .Returns(true);

        var service = serviceFactory.Create("TestService", importSourceMock.Object, importSettingsProviderMock.Object, importSettingsMock.Object);

        Assert.NotNull(service);
        Assert.Equal(2, serviceFactory.CapturedLoaders!.Count);
        Assert.Equal(2, serviceFactory.CapturedStageOptions!.Count);
        Assert.Equal(2, serviceFactory.CapturedTreeItemOptions!.Count);

        var firstLoadOptions = serviceFactory.CapturedStageOptions![0].LoadOptions;
        var secondLoadOptions = serviceFactory.CapturedStageOptions![1].LoadOptions;
        Assert.NotNull(firstLoadOptions);
        Assert.NotNull(secondLoadOptions);
        
        var firstJson = JsonSerializer.Serialize(firstLoadOptions);
        var secondJson = JsonSerializer.Serialize(secondLoadOptions);
        Assert.Contains("\"Id\":1", firstJson);
        Assert.Contains("\"Id\":2", secondJson);
    }

    [Fact]
    public void TestCreateCategoryServiceWithJsonLoaderFactory()
    {
        var treeItemLoadFactories = CreateTreeItemLoadFactories();

        var loaderServiceFactories = new List<ILoaderServiceFactory<LoadData<object>>>
        {
            new TestLoaderService2Factory(),
        };

        var categoryItemHandlerFactories = new List<IFactory<ICategoryItemHandler<Cat>>>
        {
            new TestCategoryItemHandler2Factory<Cat>(),
        };

        var serviceFactory = new TestCategoryServiceFactory<object, TestCategory, Cat>(
            new Mock<ILogger<TestCategoryService<object, TestCategory, Cat>>>().Object,
            loaderServiceFactories,
            treeItemLoadFactories,
            CreateTreeItemLoaderJsonFactoriesWithJsonLoader(),
            CreateTreeItemLoadOptionsFactories(),
            categoryItemHandlerFactories,
            new Mock<IImportServiceLogFactory>().Object);

        var importSourceMock = new Mock<IImportSource>();
        importSourceMock.Setup(x => x.Name).Returns("TestSource");
        importSourceMock.Setup(x => x.Url).Returns("http://TestSource");

        var importSettingsMock = new Mock<IImportSettings>();
        var importSettingsProviderMock = new Mock<IImportSettingsProvider>();

        var loadStageSettings = new LoadStageSettings[]
        {
            new()
            {
                ItemLoaderTypeName = "TestJsonTreeItemLoader",
                ItemOptionTypeName = "TestLoadOptions",
                ItemOptionsJson = new JsonObject(),
                LoaderOptionsJson = new JsonObject(),
                LoadDataJson = (JsonObject)JsonObject.Parse(JsonSerializer.Serialize(new { Id = 10 }))!,
            },
        };

        importSettingsProviderMock.Setup(x => x.TryGetService<LoadStageSettings[]>(importSettingsMock.Object, It.Is<string>(s => s == "LoadStages"), out loadStageSettings))
            .Returns(true);

        IServiceSettings loaderServiceSettings = new ServiceSettings
        {
            ImplementationTypeName = "TestLoaderService2"
        };
        importSettingsProviderMock.Setup(x => x.TryGetServiceSettings(importSettingsMock.Object, It.Is<string>(s => s == "Loader"), out loaderServiceSettings))
            .Returns(true);

        IServiceSettings categoryItemHandlerSettings = new ServiceSettings
        {
            ImplementationTypeName = "TestCategoryItemHandler2"
        };
        importSettingsProviderMock.Setup(x => x.TryGetServiceSettings(importSettingsMock.Object, It.Is<string>(s => s == "CategoryItemHandler"), out categoryItemHandlerSettings))
            .Returns(true);

        var service = serviceFactory.Create("TestService", importSourceMock.Object, importSettingsProviderMock.Object, importSettingsMock.Object);

        Assert.NotNull(service);
    }

    private static List<IJsonFactory<ITreeItemLoader<TestCategory>>> CreateTreeItemLoaderJsonFactoriesWithJsonLoader() =>
        [new TestJsonTreeItemLoaderFactory()];

    [Fact]
    public void TestCreateCategoryServiceThrowsInvalidOperationExceptionWhenLoaderFactoryCreateMethodThrowsIt()
    {
        var treeItemLoadFactories = CreateTreeItemLoadFactories();

        var loaderServiceMock = new Mock<ILoaderServiceFactory<LoadData<object>>>();
        var exceptionMessage = "TestLoaderService2Factory invalid";
        loaderServiceMock.Setup(x => x.Create(It.IsAny<string>(), It.IsAny<IImportSettingsProvider>(),
         It.IsAny<IImportSettings>()))
            .Throws(new InvalidOperationException(exceptionMessage));
        loaderServiceMock.Setup(x => x.GetServiceType()).Returns(typeof(TestLoaderService2));

        var loaderServiceFactories = new List<ILoaderServiceFactory<LoadData<object>>>
        {
            new TestLoaderService1Factory(),
            loaderServiceMock.Object,
        };

        var categoryItemHandlerFactories = new List<IFactory<ICategoryItemHandler<Cat>>>
        {
            new TestCategoryItemHandler1Factory<Cat>(),
            new TestCategoryItemHandler2Factory<Cat>(),
        };

        var serviceFactory = new TestCategoryServiceFactory<object, TestCategory, Cat>(
            new Mock<ILogger<TestCategoryService<object, TestCategory, Cat>>>().Object,
            loaderServiceFactories,
            treeItemLoadFactories,
            CreateTreeItemLoaderJsonFactories(),
            CreateTreeItemLoadOptionsFactories(),
            categoryItemHandlerFactories,
            new Mock<IImportServiceLogFactory>().Object);

        var importSourceMock = new Mock<IImportSource>();
        importSourceMock.Setup(x => x.Name).Returns("TestSource");
        importSourceMock.Setup(x => x.Url).Returns("http://TestSource");

        var (importSettings, importSettingsProvider) = CreateImportSettingsMock();

        var exception = Assert.Throws<InvalidOperationException>(()
            => serviceFactory.Create("TestService", importSourceMock.Object, importSettingsProvider, importSettings));

        Assert.Equal(exceptionMessage, exception.Message);
    }

    [Fact]
    public async Task TestCreateCategoryServiceThrowsExceptionWhenImportSourceIsEmpty()
    {
        var treeItemLoadFactories = CreateTreeItemLoadFactories();

        var loaderServiceFactories = new List<ILoaderServiceFactory<LoadData<object>>>
        {
            new TestLoaderService2Factory(),
        };

        var categoryItemHandlerFactories = new List<IFactory<ICategoryItemHandler<Cat>>>
        {
            new TestCategoryItemHandler2Factory<Cat>(),
        };

        var serviceFactory = new TestCategoryServiceFactory<object, TestCategory, Cat>(
            new Mock<ILogger<TestCategoryService<object, TestCategory, Cat>>>().Object,
            loaderServiceFactories,
            treeItemLoadFactories,
            CreateTreeItemLoaderJsonFactories(),
            CreateTreeItemLoadOptionsFactories(),
            categoryItemHandlerFactories,
            new Mock<IImportServiceLogFactory>().Object);

        var importSourceMock = new Mock<IImportSource>();
        importSourceMock.Setup(x => x.Name).Returns(string.Empty);
        importSourceMock.Setup(x => x.Url).Returns("http://TestSource");

        var importSettingsMock = new Mock<IImportSettings>();
        var importSettingsProviderMock = new Mock<IImportSettingsProvider>();

        // Setup LoadStages to return valid settings
        var loadStageSettings = new LoadStageSettings[]
        {
            new()
            {
                ItemLoaderTypeName = "TestTreeItemLoader",
                ItemOptionTypeName = "TestLoadOptions",
                ItemOptionsJson = new JsonObject(),
                LoaderOptionsJson = new JsonObject(),
                LoadDataJson = new JsonObject(),
            },
        };
        importSettingsProviderMock.Setup(x => x.TryGetService<LoadStageSettings[]>(importSettingsMock.Object, It.Is<string>(s => s == "LoadStages"), out loadStageSettings))
            .Returns(true);

        // Setup Loader settings
        IServiceSettings loaderServiceSettings = new ServiceSettings
        {
            ImplementationTypeName = "TestLoaderService2"
        };
        importSettingsProviderMock.Setup(x => x.TryGetServiceSettings(importSettingsMock.Object, It.Is<string>(s => s == "Loader"), out loaderServiceSettings))
            .Returns(true);

        // Setup CategoryItemHandler settings
        IServiceSettings categoryItemHandlerSettings = new ServiceSettings
        {
            ImplementationTypeName = "TestCategoryItemHandler2"
        };
        importSettingsProviderMock.Setup(x => x.TryGetServiceSettings(importSettingsMock.Object, It.Is<string>(s => s == "CategoryItemHandler"), out categoryItemHandlerSettings))
            .Returns(true);

        var exception = await Assert.ThrowsAsync<ArgumentException>(async ()
            => serviceFactory.Create("TestService", importSourceMock.Object, importSettingsProviderMock.Object, importSettingsMock.Object));

        Assert.Contains("sourceName", exception.Message, StringComparison.InvariantCultureIgnoreCase);
    }

    [Fact]
    public async Task TestCreateCategoryServiceThrowsExceptionWhenLoadStagesNotFound()
    {
        var treeItemLoadFactories = CreateTreeItemLoadFactories();

        var loaderServiceFactories = new List<ILoaderServiceFactory<LoadData<object>>>
        {
            new TestLoaderService2Factory(),
        };

        var categoryItemHandlerFactories = new List<IFactory<ICategoryItemHandler<Cat>>>
        {
            new TestCategoryItemHandler2Factory<Cat>(),
        };

        var serviceFactory = new TestCategoryServiceFactory<object, TestCategory, Cat>(
            new Mock<ILogger<TestCategoryService<object, TestCategory, Cat>>>().Object,
            loaderServiceFactories,
            treeItemLoadFactories,
            CreateTreeItemLoaderJsonFactories(),
            CreateTreeItemLoadOptionsFactories(),
            categoryItemHandlerFactories,
            new Mock<IImportServiceLogFactory>().Object);

        var importSourceMock = new Mock<IImportSource>();
        importSourceMock.Setup(x => x.Name).Returns("TestSource");
        importSourceMock.Setup(x => x.Url).Returns("http://TestSource");

        var importSettingsMock = new Mock<IImportSettings>();
        var importSettingsProviderMock = new Mock<IImportSettingsProvider>();
        string categorySourceUrl = "http://TestSource";
        importSettingsProviderMock.Setup(x => x.TryGetString(importSettingsMock.Object, It.Is<string>(s => s == "CategorySourceUrl"), out categorySourceUrl))
            .Returns(true);
        importSettingsProviderMock.Setup(x => x.TryGetService<LoadStageSettings[]>(importSettingsMock.Object, It.Is<string>(s => s == "LoadStages"), out It.Ref<LoadStageSettings[]>.IsAny))
            .Returns(false);

        var exception = await Assert.ThrowsAsync<Exception>(async ()
            => serviceFactory.Create("TestService", importSourceMock.Object, importSettingsProviderMock.Object, importSettingsMock.Object));

        Assert.Contains("LoadStages", exception.Message);
    }

    [Fact]
    public void TestCreateCategoryServiceThrowsInvalidDataExceptionWhenLoaderFactoryNotFound()
    {
        var treeItemLoadFactories = CreateTreeItemLoadFactories();

        var loaderServiceFactories = new List<ILoaderServiceFactory<LoadData<object>>>();

        var categoryItemHandlerFactories = new List<IFactory<ICategoryItemHandler<Cat>>>
        {
            new TestCategoryItemHandler2Factory<Cat>(),
        };

        var serviceFactory = new TestCategoryServiceFactory<object, TestCategory, Cat>(
            new Mock<ILogger<TestCategoryService<object, TestCategory, Cat>>>().Object,
            loaderServiceFactories,
            treeItemLoadFactories,
            CreateTreeItemLoaderJsonFactories(),
            CreateTreeItemLoadOptionsFactories(),
            categoryItemHandlerFactories,
            new Mock<IImportServiceLogFactory>().Object);

        var importSourceMock = new Mock<IImportSource>();
        importSourceMock.Setup(x => x.Name).Returns("TestSource");
        importSourceMock.Setup(x => x.Url).Returns("http://TestSource");

        var (importSettings, importSettingsProvider) = CreateImportSettingsMock();

        var exception = Assert.Throws<InvalidDataException>(()
            => serviceFactory.Create("TestService", importSourceMock.Object, importSettingsProvider, importSettings));

        Assert.Contains("Loader", exception.Message);
    }

    [Fact]
    public void TestCreateCategoryServiceThrowsInvalidDataExceptionWhenCategoryItemHandlerNotFound()
    {
        var treeItemLoadFactories = CreateTreeItemLoadFactories();

        var loaderServiceFactories = new List<ILoaderServiceFactory<LoadData<object>>>
        {
            new TestLoaderService2Factory(),
        };

        var categoryItemHandlerFactories = new List<IFactory<ICategoryItemHandler<Cat>>>();

        var serviceFactory = new TestCategoryServiceFactory<object, TestCategory, Cat>(
            new Mock<ILogger<TestCategoryService<object, TestCategory, Cat>>>().Object,
            loaderServiceFactories,
            treeItemLoadFactories,
            CreateTreeItemLoaderJsonFactories(),
            CreateTreeItemLoadOptionsFactories(),
            categoryItemHandlerFactories,
            new Mock<IImportServiceLogFactory>().Object);

        var importSourceMock = new Mock<IImportSource>();
        importSourceMock.Setup(x => x.Name).Returns("TestSource");
        importSourceMock.Setup(x => x.Url).Returns("http://TestSource");

        var (importSettings, importSettingsProvider) = CreateImportSettingsMock();

        var exception = Assert.Throws<InvalidDataException>(()
            => serviceFactory.Create("TestService", importSourceMock.Object, importSettingsProvider, importSettings));

        Assert.Contains("CategoryItemHandler", exception.Message);
    }

    [Fact]
    public void TestCreateCategoryServiceThrowsInvalidDataExceptionWhenTreeItemLoaderFactoryNotFound()
    {
        var treeItemLoadFactories = new List<ITreeItemLoaderFactory<TestCategory>>();

        var loaderServiceFactories = new List<ILoaderServiceFactory<LoadData<object>>>
        {
            new TestLoaderService2Factory(),
        };

        var categoryItemHandlerFactories = new List<IFactory<ICategoryItemHandler<Cat>>>
        {
            new TestCategoryItemHandler2Factory<Cat>(),
        };

        var serviceFactory = new TestCategoryServiceFactory<object, TestCategory, Cat>(
            new Mock<ILogger<TestCategoryService<object, TestCategory, Cat>>>().Object,
            loaderServiceFactories,
            treeItemLoadFactories,
            CreateTreeItemLoaderJsonFactories(),
            CreateTreeItemLoadOptionsFactories(),
            categoryItemHandlerFactories,
            new Mock<IImportServiceLogFactory>().Object);

        var importSourceMock = new Mock<IImportSource>();
        importSourceMock.Setup(x => x.Name).Returns("TestSource");
        importSourceMock.Setup(x => x.Url).Returns("http://TestSource");

        var (importSettings, importSettingsProvider) = CreateImportSettingsMock();

        var exception = Assert.Throws<InvalidDataException>(()
            => serviceFactory.Create("TestService", importSourceMock.Object, importSettingsProvider, importSettings));

        Assert.Contains("TestTreeItemLoader", exception.Message);
    }
}
