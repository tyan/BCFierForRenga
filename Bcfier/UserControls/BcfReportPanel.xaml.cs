using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Bcfier.Bcf;
using Bcfier.Bcf.ViewModel;
using Bcfier.Themes;


namespace Bcfier.UserControls
{
  /// <summary>
  /// ViewModel for a BcfFile
  /// </summary>
  public partial class BcfReportPanel : UserControl
  {

    public BcfReportPanel()
    {
      InitializeComponent();

      //binding set from code-behind
      //so that in the designer it still binds to the "Issues" collection
      //allowing for Design time preview
      //the binding to View is needed for filtering the collection
      IssueList.SetBinding(ItemsControl.ItemsSourceProperty, "View");
      ((INotifyCollectionChanged)IssueList.Items).CollectionChanged += IssueList_CollectionChanged;

     
    }

    private void IssueList_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
      if (e.Action == NotifyCollectionChangedAction.Add)
      {
        // scroll the new item into view   
        IssueList.ScrollIntoView(e.NewItems[0]);
        IssueList.Dispatcher.BeginInvoke(new Action(() =>
        {
          var container = IssueList.ItemContainerGenerator.ContainerFromItem(e.NewItems[0]) as ListViewItem;
          if (container == null)
            return;
          var title = FindByName("TextBox_Title", container) as TextPlaceholder;
          title?.Focus();
        }));
      }
    }

    private void Title_OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
      if (e.Key != Key.Enter)
        return;

      var title = (TextPlaceholder)sender;
      title.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
      Keyboard.ClearFocus();
      e.Handled = true;
    }

    private void BcfReportPanel_OnLoaded(object sender, RoutedEventArgs e)
    {
    }


    private void CommentsTab_OnSelected(object sender, RoutedEventArgs e)
    {
      if (e.OriginalSource == sender)
        FocusGeneralCommentEditor();
    }

    private void GeneralComments_OnLoaded(object sender, RoutedEventArgs e)
    {
      FocusGeneralCommentEditor();
    }

    private void FocusGeneralCommentEditor()
    {
      Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
      {
        if (!CommentsTab.IsSelected || !ViewCommList.IsVisible || ViewCommList.Items.Count == 0)
          return;

        var item = ViewCommList.Items[0];
        ViewCommList.ScrollIntoView(item);
        ViewCommList.UpdateLayout();

        var container = ViewCommList.ItemContainerGenerator.ContainerFromItem(item) as ListViewItem;
        if (container == null)
          return;

        var editor = FindByName("TextBoxComment", container) as TextPlaceholder;
        editor?.Focus();
      }));
    }
   

    private FrameworkElement FindByName(string name, FrameworkElement root)
    {
      var tree = new Stack<FrameworkElement>();
      tree.Push(root);

      while (tree.Count > 0)
      {
        FrameworkElement current = tree.Pop();
        if (current.Name == name)
          return current;

        int count = VisualTreeHelper.GetChildrenCount(current);
        for (int i = 0; i < count; ++i)
        {
          DependencyObject child = VisualTreeHelper.GetChild(current, i);
          if (child is FrameworkElement)
            tree.Push((FrameworkElement)child);
        }
      }

      return null;
    }

    private void SearchBox_OnKeyDown(object sender, KeyEventArgs e)
    {
     if(e.Key== Key.Enter)
       Keyboard.ClearFocus();
    }
  }
}
