using Import.Catalog.Category.Interfaces;
using Import.Interfaces;
using Import.TreeItem;
using Microsoft.Extensions.Logging;

namespace Import.Catalog.Category.Service;

public class CategoryTimerService<TLoadOptions, TTreeCategory, TCategory> : CategoryService<TLoadOptions, TTreeCategory, TCategory>
   where TTreeCategory : ITreeItem
   where TCategory : ICategory, new()
   where TLoadOptions : class
{
    private readonly int _defaultInterval = 3600;

    private readonly PeriodicTimer _timer;

    public CategoryTimerService(ILogger logger,
                                string name,
                                ILoaderService<LoadData<TLoadOptions>> loader,
                                string sourceName,
                                string url,
                                IEnumerable<ITreeItemLoader<TTreeCategory>> categoryLoadStages,
                                ICategoryItemHandler<TCategory> itemHandler,
                                IEnumerable<CategoryStageOption<TLoadOptions>> categoryStageLoadOptions, 
                                IEnumerable<ITreeItemLoadOptions> stageTreeItemLoadOptions,
                                int? timerSecondsInterval = null)
     : base(logger,
      name,
       loader,
        sourceName,
        url,
         categoryLoadStages,
          itemHandler,
      categoryStageLoadOptions,
       stageTreeItemLoadOptions)
    {
        _timer = new(TimeSpan.FromSeconds(timerSecondsInterval ?? _defaultInterval));
    }

    protected override void Dispose()
    {
        _timer.Dispose();
        base.Dispose();
    }

    protected override async Task ProcessAsync(CancellationToken stoppingToken)
    {
        await base.ProcessAsync(stoppingToken);

        while ((await _timer.WaitForNextTickAsync(stoppingToken).AsTask()) && !stoppingToken.IsCancellationRequested)
        {
            await LoadCategoriesAsync(stoppingToken);
        }
    }
}