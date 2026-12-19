using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Bcfier.Data
{
  public static class Globals
  {
    public static List<string> OpenStatuses = new List<string>();
    public static List<string> OpenTypes = new List<string>();

    private static IEnumerable<string> availStatuses = new List<string>();
    private static IEnumerable<string> availTypes = new List<string>();

    public static string DefaultStatus => availStatuses.FirstOrDefault()
      ?? Localization.LocValueGetter.Get("DefaultIssueStatus");
    public static string DefaultType => availTypes.FirstOrDefault()
      ?? Localization.LocValueGetter.Get("DefaultIssueType");

    //join with the list of statuses from other open BCFs
    public static IEnumerable<string> AvailStatuses
    {
      get
      {
        var statuses = availStatuses.Any() ? availStatuses : new[] { DefaultStatus };
        return statuses.Union(OpenStatuses);
      }
    }

    public static void SetStatuses(string statusString)
    {
      availStatuses = (statusString ?? string.Empty).Split(',')
        .Select(o => o.Trim()).Where(o => !string.IsNullOrWhiteSpace(o)).ToList();
    }

    //join with the list of types from other open BCFs
    public static IEnumerable<string> AvailTypes
    {
      get
      {
        var types = availTypes.Any() ? availTypes : new[] { DefaultType };
        return types.Union(OpenTypes);
      }
    }

    public static void SetTypes(string statusTypes)
    {
      availTypes = (statusTypes ?? string.Empty).Split(',')
        .Select(o => o.Trim()).Where(o => !string.IsNullOrWhiteSpace(o)).ToList();
    }
  }
}
