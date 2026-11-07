using Bcfier.Bcf.Model;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using System.Xml.Schema;

namespace Tests
{
  internal static class Utils
  {
    internal static BcfProject CreateConformantProject(string outputDir)
    {
      return new BcfProject
      {
        TempPath = Path.Combine(outputDir, "temp", Guid.NewGuid().ToString()),
        Issues =
        {
          // conformant 2.1: CreationAuthor present, no plural legacy elements
          new BcfIssue(new BcfTopic { CreationAuthor = "someone@example.com" })
        }
      };
    }

    internal static string CreateBcfFile(string outputDir, string fileName, params string[] entryNames)
    {
      return CreateBcfZip(outputDir, fileName, archive =>
      {
        foreach (var entryName in entryNames)
          archive.CreateEntry(entryName);
      });
    }

    internal static string CreateBcfZip(string outputDir, string fileName, Action<ZipArchive> configure)
    {
      Directory.CreateDirectory(outputDir);
      var outPath = Path.Combine(outputDir, fileName);
      using (var archive = ZipFile.Open(outPath, ZipArchiveMode.Create))
      {
        configure(archive);
      }
      return outPath;
    }

    internal static string ReadBcfEntry(string bcfPath, Func<ZipArchiveEntry, bool> predicate)
    {
      using (var archive = ZipFile.OpenRead(bcfPath))
      {
        var entry = archive.Entries.Single(predicate);
        using (var stream = entry.Open())
        using (var reader = new StreamReader(stream))
          return reader.ReadToEnd();
      }
    }

    internal static void AssertXsdValid(string bcfPath)
    {
      var schemasDir = Path.Combine(AppContext.BaseDirectory, "Schemas", "release_2_1");
      var totalErrors = 0;
      using (var archive = ZipFile.OpenRead(bcfPath))
      {
        foreach (var entry in archive.Entries)
        {
          string xsdFile;
          if (entry.Name == "markup.bcf")
            xsdFile = "markup.xsd";
          else if (entry.Name == "project.bcfp")
            xsdFile = "project.xsd";
          else if (entry.Name == "bcf.version")
            xsdFile = "version.xsd";
          else if (entry.Name.EndsWith(".bcfv", StringComparison.OrdinalIgnoreCase))
            xsdFile = "visinfo.xsd";
          else
            continue;

          using (var schemaStream = File.OpenRead(Path.Combine(schemasDir, xsdFile)))
          {
            var schema = XmlSchema.Read(schemaStream, null);
            Assert.That(schema, Is.Not.Null, $"schema '{xsdFile}' must be readable");
            var set = new XmlSchemaSet();
            set.Add(schema!);

            var entryErrors = 0;
            var entryMessages = new List<string>();
            using (var entryStream = entry.Open())
            {
              var doc = XDocument.Load(entryStream);
              doc.Validate(set, (o, e) => { entryErrors++; entryMessages.Add(e.Message); });
            }
            Assert.That(entryErrors, Is.Zero,
              $"entry '{entry.FullName}' must be valid against '{xsdFile}': {string.Join("; ", entryMessages)}");
            totalErrors += entryErrors;
          }
        }
      }
      Assert.That(totalErrors, Is.Zero);
    }
  }
}
