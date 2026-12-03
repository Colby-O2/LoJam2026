using UnityEngine;

namespace Horology
{
    public class WatchWorkbench : MonoBehaviour
    {
        private WatchController _activeWatch;
        private WatchToolController _toolController;
        private WatchInteractor _interactor;
        private WatchTooltipUI _tooltip;

        public WatchController ActiveWatch => _activeWatch;
        public WatchToolController ToolController => _toolController;
        public WatchInteractor Interactor => _interactor;

        public void Initialize(
            WatchController watch,
            WatchBuildContext ctx,
            WatchTooltipCatalogSO tooltipCatalog,
            WatchToolCatalogSO toolCatalog)
        {
            _activeWatch = watch;

            _tooltip = GetComponent<WatchTooltipUI>() ?? gameObject.AddComponent<WatchTooltipUI>();
            _tooltip.Initialize(tooltipCatalog);

            _toolController = GetComponent<WatchToolController>() ?? gameObject.AddComponent<WatchToolController>();
            _toolController.Initialize(watch, ctx, toolCatalog);

            _interactor = GetComponent<WatchInteractor>() ?? gameObject.AddComponent<WatchInteractor>();
            _interactor.BindWatch(watch, _toolController, _tooltip);
        }

        public void SetActiveWatch(WatchController watch)
        {
            _activeWatch = watch;
            _toolController?.SetActiveWatch(watch);
            _interactor?.BindWatch(watch, _toolController, _tooltip);
        }
    }
}