using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Bcfier.Data;
using Bcfier.UserControls;
using Bcfier.Bcf.Model;
using Bcfier.Bcf.ViewModel;
using NUnit.Framework;

namespace Tests;

[TestFixture]
[Apartment(ApartmentState.STA)]
public class BcfReportPanelTests
{
  [Test]
  public void New_project_panel_can_be_created_and_arranged()
  {
    var project = new BcfProject();
    project.Issues.Add(new BcfIssue());
    var panel = new BcfReportPanel
    {
      DataContext = new BcfFileVM(project)
    };
    panel.Measure(new Size(800, 600));
    panel.Arrange(new Rect(0, 0, 800, 600));
    panel.UpdateLayout();
  }

  [Test]
  public void Status_dropdown_without_configured_options_can_be_opened()
  {
    Globals.SetStatuses(string.Empty);
    Globals.SetTypes(string.Empty);
    var project = new BcfProject();
    project.Issues.Add(new BcfIssue());
    var panel = new BcfReportPanel { DataContext = new BcfFileVM(project) };
    panel.Measure(new Size(800, 600));
    panel.Arrange(new Rect(0, 0, 800, 600));
    panel.UpdateLayout();

    var window = new Window { Content = panel, Width = 800, Height = 600, ShowInTaskbar = false };
    try
    {
      window.Show();
      panel.UpdateLayout();
      Assert.That(OpenComboBoxes(panel), Is.EqualTo(2));
    }
    finally
    {
      window.Close();
    }
  }

  private static int OpenComboBoxes(DependencyObject parent)
  {
    int openedCount = 0;
    for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
    {
      var child = VisualTreeHelper.GetChild(parent, i);
      if (child is ComboBox comboBox)
      {
        comboBox.IsDropDownOpen = true;
        comboBox.UpdateLayout();
        comboBox.IsDropDownOpen = false;
        openedCount++;
      }
      else
        openedCount += OpenComboBoxes(child);
    }
    return openedCount;
  }
}
