using System;
using System.Collections.Generic;

namespace Bcfier.Bcf.Model
{
  /// <summary>
  /// Version-neutral domain model of an opened BCF project.
  /// </summary>
  public class BcfProject
  {
    public Guid Id { get; set; }
    public string ProjectName { get; set; }
    public Guid ProjectId { get; set; }
    public string Filename { get; set; }
    public string Fullname { get; set; }
    public string TempPath { get; set; }

    /// <summary>
    /// Format detected when this project was loaded. Preserved across saves as source provenance.
    /// New projects default to BCF 2.1.
    /// </summary>
    public ProjectFormat SourceFormat { get; set; } = ProjectFormat.Bcf21;

    public List<BcfIssue> Issues { get; set; } = new List<BcfIssue>();

    public BcfProject()
    {
      Id = Guid.NewGuid();
      TempPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "BCFier", Id.ToString());
    }
  }
}
