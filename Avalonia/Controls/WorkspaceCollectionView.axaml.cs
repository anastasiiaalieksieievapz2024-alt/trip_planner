using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using TripPlanner.Avalonia.ViewModels;

namespace TripPlanner.Avalonia.Controls;

public partial class WorkspaceCollectionView : UserControl
{
    public WorkspaceCollectionView() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs args)
    {
        base.OnAttachedToVisualTree(args);
        LoadCollection();
    }

    protected override void OnDataContextChanged(EventArgs args)
    {
        base.OnDataContextChanged(args);
        if (this.IsAttachedToVisualTree())
        {
            LoadCollection();
        }
    }

    private void LoadCollection()
    {
        if (DataContext is WorkspaceCollectionViewModel collection)
        {
            _ = collection.EnsureLoadedAsync();
        }
    }
}
