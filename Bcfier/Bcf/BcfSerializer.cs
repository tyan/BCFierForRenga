using Bcfier.Bcf.Bcf2;
using System;
using System.Collections.Generic;
using System.IO.Compression;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using System.Diagnostics;
using System.Windows.Controls;

namespace Bcfier.Bcf
{
  internal class BcfSerializer
  {
    public static string FileExtension
    {
      get { return ".bcf"; }
    }
    public static BcfFile load(string filePath)
    {
      if (!File.Exists(filePath) || !String.Equals(Path.GetExtension(filePath), FileExtension, StringComparison.InvariantCultureIgnoreCase))
        return null;

      var bcf = new BcfFile();
      bcf.Filename = Path.GetFileNameWithoutExtension(filePath);
      bcf.Fullname = filePath;

      using (ZipArchive archive = ZipFile.OpenRead(filePath))
      {
        archive.ExtractToDirectory(bcf.TempPath);
      }

      var projectFile = Path.Combine(bcf.TempPath, "project.bcfp");
      if (File.Exists(projectFile))
      {
        var project = DeserializeProject(projectFile);
        var projectId = Guid.NewGuid();
        if (Guid.TryParse(project.Project.ProjectId, out projectId))
          bcf.ProjectId = projectId;
      }

      // Add issues for each subfolder
      foreach (var dirInfo in new DirectoryInfo(bcf.TempPath).GetDirectories())
      {
        //An issue needs at least the markup file
        var markupFile = Path.Combine(dirInfo.FullName, "markup.bcf");
        if (!File.Exists(markupFile))
          continue;

        var issue = DeserializeMarkup(markupFile);
        Trace.Assert(issue != null);

        // Topic is required by the BCF 2.1 schema (minOccurs="1"); a markup without it is
        // an invalid archive — fail with a clear error instead of an NRE in the ordering below.
        if (issue.Topic == null)
          throw new InvalidDataException($"markup.bcf without Topic: '{markupFile}'");

        DeserializeViewpoints(issue, dirInfo);

        if (issue.Comment == null)
          issue.Comment = new List<Bcf2.Comment>();
        if (issue.Viewpoints == null)
          issue.Viewpoints = new List<Bcf2.ViewPoint>();

        issue.Comment = issue.Comment.OrderBy(x => x.Date).ToList();
        issue.Viewpoints = issue.Viewpoints.OrderBy(x => x.Index).ToList();

        bcf.Issues.Add(issue);
      }

      bcf.Issues = bcf.Issues.OrderBy(x => x.Topic.Index).ToList();
      return bcf;
    }

    private static void DeserializeViewpoints(Markup issue, DirectoryInfo issueDirInfo)
    {
      //Is a BCF 2 file, has multiple viewpoints
      if (issue.Viewpoints == null || issue.Viewpoints.Count == 0)
        return;

      foreach (var viewpoint in issue.Viewpoints)
      {
        string viewpointpath = Path.Combine(issueDirInfo.FullName, viewpoint.Viewpoint);
        if (!File.Exists(viewpointpath))
          throw new InvalidDataException($"Missing '{viewpoint.Viewpoint}' referenced in markup.");

        //deserializing the viewpoint into the issue
        viewpoint.VisInfo = DeserializeViewpoint(viewpointpath);
      }
    }

    private static VisualizationInfo DeserializeViewpoint(string path)
    {
      using (var viewpointFile = new FileStream(path, FileMode.Open))
      {
        var serializerS = new XmlSerializer(typeof(VisualizationInfo));
        return serializerS.Deserialize(viewpointFile) as VisualizationInfo;
      }
    }

    private static Markup DeserializeMarkup(string path)
    {
      using (var markupFile = new FileStream(path, FileMode.Open))
      {
        var serializerM = new XmlSerializer(typeof(Markup));
        return serializerM.Deserialize(markupFile) as Markup;
      }
    }

    private static ProjectExtension DeserializeProject(string path)
    {
      using (var markupFile = new FileStream(path, FileMode.Open))
      {
        var serializerM = new XmlSerializer(typeof(ProjectExtension));
        return serializerM.Deserialize(markupFile) as ProjectExtension;
      }
    }
  }
}
