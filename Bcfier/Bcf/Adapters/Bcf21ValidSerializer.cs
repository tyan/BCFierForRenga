using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Serialization;
using Bcfier.Bcf.Bcf21;

namespace Bcfier.Bcf.Adapters
{
  /// <summary>
  /// Schema-valid BCF 2.1 codec: writes/reads .bcf zip containers whose XML is valid
  /// against the official release_2_1 XSDs. The only save codec of the adapter;
  /// the legacy <c>BcfSerializer</c> remains a read-only fallback for old files.
  /// Same zip layout as the legacy codec (bcf.version, project.bcfp, guid/markup.bcf,
  /// guid/*.bcfv, snapshots).
  /// </summary>
  internal static class Bcf21ValidSerializer
  {
    public static string FileExtension
    {
      get { return ".bcf"; }
    }

    /// <summary>
    /// Serializes the container into a schema-valid .bcf file. Viewpoint payloads (.bcfv)
    /// and snapshots are copied from the container's TempPath folder (guid subfolders),
    /// as written by <see cref="Bcfier.Bcf.ViewModel.BcfFileVM"/> when adding views.
    /// </summary>
    public static bool Save(Bcf21File bcf, string filename)
    {      
      
      if (bcf.ProjectId == Guid.Empty)
        bcf.ProjectId = Guid.NewGuid();

      // Keep the persistent workspace available for materialized payloads, but never use it
      // as the archive source.
      Directory.CreateDirectory(bcf.TempPath);
      var stagingPath = Path.Combine(Path.GetTempPath(), "BCFier", "staging", Guid.NewGuid().ToString());
      Directory.CreateDirectory(stagingPath);
      try
      {
        var bcfProject = new ProjectExtension
        {
          Project = new Project
          {
            Name = string.IsNullOrEmpty(bcf.ProjectName) ? bcf.Filename : bcf.ProjectName,
            ProjectId = bcf.ProjectId.ToString()
          },
          // Required by project.xsd; no project-specific extension schema is used.
          ExtensionSchema = string.Empty
        };
        var bcfVersion = new Bcf21.Version { VersionId = "2.1", DetailedVersion = "2.1" };

        var serializerP = new XmlSerializer(typeof(ProjectExtension));
        using (var writerP = new FileStream(Path.Combine(stagingPath, "project.bcfp"), FileMode.Create))
          serializerP.Serialize(writerP, bcfProject);

        var serializerVers = new XmlSerializer(typeof(Bcf21.Version));
        using (var writerVers = new FileStream(Path.Combine(stagingPath, "bcf.version"), FileMode.Create))
          serializerVers.Serialize(writerVers, bcfVersion);

        var serializerV = new XmlSerializer(typeof(VisualizationInfo));
        var serializerM = new XmlSerializer(typeof(Markup));

        var i = 0;
        foreach (var issue in bcf.Issues)
        {
          issue.Topic.Index = i;
          issue.Topic.IndexSpecified = true;
          i++;

          string issuePath = Path.Combine(stagingPath, issue.Topic.Guid);
          Directory.CreateDirectory(issuePath);

          for (var l = 0; l < issue.Viewpoints.Length; l++)
            issue.Viewpoints[l].Index = l;

          using (var writerM = new FileStream(Path.Combine(issuePath, "markup.bcf"), FileMode.Create))
            serializerM.Serialize(writerM, issue);

          foreach (var bcfViewpoint in issue.Viewpoints)
          {
            var visInfo = bcfViewpoint.VisInfo;
            if (visInfo == null)
              continue;
            using (var writerV = new FileStream(Path.Combine(issuePath, bcfViewpoint.Viewpoint), FileMode.Create))
              serializerV.Serialize(writerV, visInfo);

            CopySnapshot(bcf.TempPath, issue.Topic.Guid, bcfViewpoint.Snapshot, issuePath);
          }
        }

        // backslashes in entry names would break non-Windows readers (BCFier issue #11)
        var outputDirectory = Path.GetDirectoryName(Path.GetFullPath(filename));
        var temporaryOutput = Path.Combine(
          outputDirectory,
          Path.GetFileName(filename) + "." + DateTime.Now.ToString("MMddHHmmss") + ".tmp");
        try
        {
          ZipFile.CreateFromDirectory(
            stagingPath,
            temporaryOutput,
            CompressionLevel.Optimal,
            false,
            new Bcfier.Bcf.ZipEncoder());

          if (File.Exists(filename))
            File.Replace(temporaryOutput, filename, null);
          else
            File.Move(temporaryOutput, filename);
        }
        finally
        {
          if (File.Exists(temporaryOutput))
            File.Delete(temporaryOutput);
        }

        bcf.Filename = Path.GetFileNameWithoutExtension(filename);
        bcf.Fullname = Path.GetFullPath(filename);
        return true;
      }
      finally
      {
        if (Directory.Exists(stagingPath))
          Directory.Delete(stagingPath, true);
      }
    }

    private static void CopySnapshot(string tmpPath, string issueGuid, string snapshotName, string stagingIssuePath)
    {
      if (string.IsNullOrWhiteSpace(snapshotName))
        return;

      var sourcePath = Path.Combine(tmpPath, issueGuid, snapshotName);
      if (File.Exists(sourcePath))
        File.Copy(sourcePath, Path.Combine(stagingIssuePath, snapshotName));
    }

    /// <summary>
    /// Reads a schema-valid .bcf file into a container. Viewpoint payloads (.bcfv) and
    /// snapshots are extracted to the container's TempPath (guid subfolders), where the
    /// rest of the application expects them.
    /// </summary>
    public static Bcf21File Load(string filePath)
    {
      if (!File.Exists(filePath) || !String.Equals(Path.GetExtension(filePath), FileExtension, StringComparison.InvariantCultureIgnoreCase))
        return null;

      var bcf = new Bcf21File();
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
        // An issue needs at least the markup file
        var markupFile = Path.Combine(dirInfo.FullName, "markup.bcf");
        if (!File.Exists(markupFile))
          continue;

        var issue = DeserializeMarkup(markupFile);
        Trace.Assert(issue != null);

        // Topic is required by the BCF 2.1 schema (minOccurs="1"); an archive without it is
        // invalid — fail with a clear error instead of an NRE in the ordering below.
        if (issue.Topic == null)
          throw new InvalidDataException($"markup.bcf without Topic: '{markupFile}'");

        DeserializeViewpoints(issue, dirInfo);

        bcf.Issues.Add(issue);
      }

      bcf.Issues = bcf.Issues.OrderBy(x => x.Topic.Index).ToList();
      return bcf;
    }

    private static void DeserializeViewpoints(Markup issue, DirectoryInfo issueDirInfo)
    {
      // viewpoint payloads are separate .bcfv files referenced by markup
      if (issue.Viewpoints == null || issue.Viewpoints.Length == 0)
        return;

      foreach (var viewpoint in issue.Viewpoints)
      {
        string viewpointpath = Path.Combine(issueDirInfo.FullName, viewpoint.Viewpoint);
        if (!File.Exists(viewpointpath))
          throw new InvalidDataException($"Missing '{viewpoint.Viewpoint}' referenced in markup.");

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
