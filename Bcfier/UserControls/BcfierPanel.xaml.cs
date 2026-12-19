using System;
using System.Collections;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Xml.Linq;
using Bcfier.Bcf;
using Bcfier.Bcf.Model;
using Bcfier.Bcf.ViewModel;
using Bcfier.Data.Utils;
using Bcfier.Windows;
using Bcfier.Data;
using Version = System.Version;
using Bcfier.Localization;


namespace Bcfier.UserControls
{
  /// <summary>
  /// Main panel UI and logic that need to be used by all modules
  /// </summary>
  public partial class BcfierPanel : UserControl
  {
    //my data context
    private readonly BcfContainer _bcf = new BcfContainer();
    private Window _hostWindow;

    public BcfierPanel()
    {
      InitializeComponent();
      Loaded += BcfierPanel_OnLoaded;
      Unloaded += BcfierPanel_OnUnloaded;
      DataContext = _bcf;
      _bcf.UpdateDropdowns();
      MainMenuPopup.PlacementTarget = MenuBtn;
      MainMenuPopup.Placement = PlacementMode.Custom;
      MainMenuPopup.CustomPopupPlacementCallback = MainMenuPopup_OnCustomPopupPlacement;
      //top menu buttons and events
      MenuBtn.Click += delegate { OpenMainMenu(); };
      NewBcfBtn.Click += delegate
      {
        CloseMainMenu();
        _bcf.NewFile();
        OnAddIssue(null, null);
      };
      OpenBcfBtn.Click += delegate
      {
        CloseMainMenu();
        _bcf.OpenFile();
        _bcf.UpdateDropdowns();
      };
      //OpenProjectBtn.Click += OnOpenWebProject;
      SaveBcfBtn.Click += delegate
      {
        CloseMainMenu();
        _bcf.SaveFile(SelectedBcf());
      };
      MergeBcfBtn.Click += delegate
      {
        CloseMainMenu();
        _bcf.MergeFiles(SelectedBcf());
      };
      SettingsBtn.Click += delegate
      {
        CloseMainMenu();
        var s = new Settings();
        s.ShowDialog();
        //update bcfs with new statuses and types
        if (s.DialogResult.HasValue && s.DialogResult.Value)
        {
          _bcf.UpdateDropdowns();
        }

      };
      HelpBtn.Click += delegate
      {
        CloseMainMenu();
        HelpBtnOnClick(null, null);
      };
    }

    private void BcfierPanel_OnLoaded(object sender, RoutedEventArgs e)
    {
      _hostWindow = Window.GetWindow(this);
      if (_hostWindow == null)
        return;

      _hostWindow.StateChanged += HostWindow_OnStateChanged;
      _hostWindow.Deactivated += HostWindow_OnDeactivated;
      _hostWindow.IsVisibleChanged += HostWindow_OnIsVisibleChanged;
    }

    private void BcfierPanel_OnUnloaded(object sender, RoutedEventArgs e)
    {
      if (_hostWindow == null)
        return;

      _hostWindow.StateChanged -= HostWindow_OnStateChanged;
      _hostWindow.Deactivated -= HostWindow_OnDeactivated;
      _hostWindow.IsVisibleChanged -= HostWindow_OnIsVisibleChanged;
      _hostWindow = null;
    }

    private void HostWindow_OnStateChanged(object sender, EventArgs e)
    {
      if (_hostWindow != null && _hostWindow.WindowState == WindowState.Minimized)
        CloseMainMenu();
    }

    private void HostWindow_OnDeactivated(object sender, EventArgs e)
    {
      CloseMainMenu();
    }

    private void HostWindow_OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
      if (_hostWindow == null || !_hostWindow.IsVisible)
        CloseMainMenu();
    }

    private CustomPopupPlacement[] MainMenuPopup_OnCustomPopupPlacement(Size popupSize, Size targetSize, Point offset)
    {
      var placement = new CustomPopupPlacement(new Point(0, targetSize.Height), PopupPrimaryAxis.Horizontal);
      return new[] { placement };
    }

    private void OpenMainMenu()
    {
      MainMenuPopup.IsOpen = true;
      MenuDismissLayer.Visibility = Visibility.Visible;
    }

    private void CloseMainMenu()
    {
      MainMenuPopup.IsOpen = false;
      MenuDismissLayer.Visibility = Visibility.Collapsed;
    }

    private void MainMenuPopup_OnClosed(object sender, EventArgs e)
    {
      MenuDismissLayer.Visibility = Visibility.Collapsed;
    }

    private void MenuDismissLayer_OnMouseDown(object sender, MouseButtonEventArgs e)
    {
      CloseMainMenu();
    }

    private void SaveAs_Click(object sender, RoutedEventArgs e)
    {
      CloseMainMenu();
      _bcf.SaveAsFile(SelectedBcf());
    }


    private bool AskAndSaveBcf(BcfFileVM bcf)
    {
      if (bcf.HasBeenSaved || !bcf.Issues.Any())
        return true;

      var answer = MessageBox.Show(bcf.Filename + LocValueGetter.Get("ModifiedProject"), LocValueGetter.Get("Save"),
      MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
      if (answer == MessageBoxResult.Yes)
      {
        _bcf.SaveFile(bcf);
        return true;
      }
      else if (answer == MessageBoxResult.No)
        return true;
      else
        return false;
    }

    #region commands
    private void OnDeleteIssues(object sender, ExecutedRoutedEventArgs e)
    {
      try
      {
        if (SelectedBcf() == null)
          return;

        var selItems = e.Parameter as IList;
        var issues = selItems.Cast<IssueVM>().ToList();
        if (!issues.Any())
        {
          Utils.ShowInfoMessageBox(LocValueGetter.Get("NoIssue"));
          return;
        }

        //Are you sure you want to delete comments? Number of comments to delete: 8

        var deleteIssuesCaption = LocValueGetter.Get("DeleteIssuesCaption");
        var deleteIssuesMessage = LocValueGetter.Get("DeletionConfirmation");
        var answer = MessageBox.Show(deleteIssuesMessage, deleteIssuesCaption, MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer == MessageBoxResult.No)
          return;

        SelectedBcf().RemoveIssues(issues);

      }
      catch (System.Exception ex)
      {
        // Log exception
        Utils.ShowErrorMessageBox(LocValueGetter.Get("IssueDeletionError"), ex);
      }
    }

    private void OnAddComment(object sender, ExecutedRoutedEventArgs e)
    {
      try
      {
        if (SelectedBcf() == null)
          return;
        var values = (object[])e.Parameter;
        var view = values[0] as ViewPointVM;
        var issue = values[1] as IssueVM;
        var content = values[2].ToString();
        //var status = (values[3] == null) ? "" : values[3].ToString();
        //var verbalStatus = values[4].ToString();
        if (issue == null)
        {
          MessageBox.Show(LocValueGetter.Get("NoIssue"), LocValueGetter.Get("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
          return;
        }

        var c = new BcfComment
        {
          Guid = Guid.NewGuid(),
          Comment = content,
          Date = DateTime.Now,
          Author = Utils.GetUsername(),
          ViewpointGuid = view != null ? view.Guid : (Guid?)null
        };

        issue.Comment.Add(CommentVM.FromModel(c));

        SelectedBcf().HasBeenSaved = false;
      }
      catch (System.Exception ex)
      {
        // Log exception
        Utils.ShowErrorMessageBox(LocValueGetter.Get("AddingCommentError"), ex);
      }
    }
    private void OnDeleteComment(object sender, ExecutedRoutedEventArgs e)
    {
      try
      {
        if (SelectedBcf() == null)
          return;
        var values = (object[])e.Parameter;
        var comment = values[0] as CommentVM;
        //  var comments = selItems.Cast<Comment>().ToList();
        var issue = (IssueVM)values[1];
        if (issue == null)
        {
          MessageBox.Show(LocValueGetter.Get("NoIssue"), LocValueGetter.Get("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
          return;
        }
        if (comment == null)
        {
          MessageBox.Show(LocValueGetter.Get("NoComment"), LocValueGetter.Get("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
          return;
        }
        MessageBoxResult answer = MessageBox.Show(
          LocValueGetter.Get("DeleteComment"),
           LocValueGetter.Get("Delete"), MessageBoxButton.YesNo, MessageBoxImage.Question);
        //MessageBoxResult answer = MessageBox.Show(
        //  String.Format("Are you sure you want to\nDelete {0} Comment{1}?", comments.Count, (comments.Count > 1) ? "s" : ""),
        //   "Delete Issue?", MessageBoxButton.YesNo, MessageBoxImage.Question);

        if (answer == MessageBoxResult.No)
          return;

        SelectedBcf().RemoveComment(comment, issue);
      }
      catch (System.Exception ex)
      {
        // Log exception
        Utils.ShowErrorMessageBox(LocValueGetter.Get("CommentDeletionError"), ex);
      }
    }

    private void OnDeleteView(object sender, ExecutedRoutedEventArgs e)
    {
      try
      {

        if (SelectedBcf() == null)
          return;
        var values = (object[])e.Parameter;
        var view = values[0] as ViewPointVM;
        var issue = (IssueVM)values[1];
        if (issue == null)
        {
          MessageBox.Show(LocValueGetter.Get("NoIssue"), LocValueGetter.Get("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
          return;
        }
        if (view == null)
        {
          MessageBox.Show(LocValueGetter.Get("NoView"), LocValueGetter.Get("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
          return;
        }
        var delComm = true;

        MessageBoxResult answer = MessageBox.Show(LocValueGetter.Get("DeleteLinkedComments"),
           LocValueGetter.Get("Delete"), MessageBoxButton.YesNoCancel, MessageBoxImage.Question);

        if (answer == MessageBoxResult.Cancel)
          return;
        if (answer == MessageBoxResult.No)
          delComm = false;

        SelectedBcf().RemoveView(view, issue, delComm);
      }
      catch (System.Exception ex)
      {
        // Log exception
        Utils.ShowErrorMessageBox(LocValueGetter.Get("ViewDeletionError"), ex);
      }
    }
    private void OnAddIssue(object sender, ExecutedRoutedEventArgs e)
    {
      try
      {

        if (SelectedBcf() == null)
          return;

        var issue = new IssueVM(new BcfIssue(DateTime.Now));
        SelectedBcf().AddIssue(issue);
        SelectedBcf().SelectedIssue = issue;

      }
      catch (System.Exception ex)
      {
        Utils.ShowErrorMessageBox(LocValueGetter.Get("AddingIssueError"), ex);
      }
    }
    private void HasIssueSelected(object sender, CanExecuteRoutedEventArgs e)
    {
      if (SelectedBcf().SelectedIssue != null)
        e.CanExecute = true;
      else
        e.CanExecute = false;

    }
    private void OnOpenSnapshot(object sender, ExecutedRoutedEventArgs e)
    {
      try
      {
        var view = e.Parameter as ViewPointVM;
        if (view == null || !File.Exists(view.SnapshotPath))
        {
          Utils.ShowErrorMessageBox(LocValueGetter.Get("UnexistingSnapshot"));
          return;
        }

        var processInfo = new ProcessStartInfo(view.SnapshotPath);
        processInfo.UseShellExecute = true;
        Process.Start(processInfo);
      }
      catch (System.Exception ex)
      {
        Utils.ShowErrorMessageBox(LocValueGetter.Get("OpeningSnapshotError"), ex);
      }
    }

    private void OnCloseBcf(object sender, ExecutedRoutedEventArgs e)
    {
      try
      {
        var guid = Guid.Parse(e.Parameter.ToString());
        var bcfs = _bcf.BcfFiles.Where(x => x.Id.Equals(guid));
        if (!bcfs.Any())
          return;
        var bcf = bcfs.First();

        if (AskAndSaveBcf(bcf))
          _bcf.CloseFile(bcf);
      }
      catch (System.Exception ex)
      {
        Utils.ShowErrorMessageBox(LocValueGetter.Get("ClosingFileError"), ex);
      }
    }

    private void CommandBinding_CanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
      var target = e.Source as Control;

      if (target != null)
      {
        e.CanExecute = true;
      }
      else
      {
        e.CanExecute = false;
      }
    }
    #endregion
    #region events 

    private void OnOpenWebProject(object sender, RoutedEventArgs routedEventArgs)
    {

    }

    public void BcfFileClicked(string path)
    {
      _bcf.OpenFile(path);
    }
    //prompt to save bcf
    //delete temp folders
    public bool TryCloseAllBcfs()
    {
      foreach (var bcf in _bcf.BcfFiles)
        // Something was not saved and user has discarded saving
        if (!AskAndSaveBcf(bcf))
          return false;

      _bcf.CloseAllFiles();
      return true;
    }
    private void HelpBtnOnClick(object sender, RoutedEventArgs routedEventArgs)
    {
      try
      {
        string url = LocValueGetter.Get("HelpGuideUrl"); ;
        var processInfo = new ProcessStartInfo(url);
        processInfo.UseShellExecute = true;

        Process.Start(processInfo);
      }
      catch (System.Exception ex)
      {
        Utils.ShowErrorMessageBox(LocValueGetter.Get("UnknownError"), ex);
      }
    }

    #endregion

    #region shortcuts
    public BcfFileVM SelectedBcf()
    {
      if (BcfTabControl.SelectedIndex == -1 || _bcf.BcfFiles.Count <= BcfTabControl.SelectedIndex)
        return null;
      return _bcf.BcfFiles.ElementAt(BcfTabControl.SelectedIndex);
    }
    #endregion


  }
}
