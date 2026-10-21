using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Documents;

public static class DocumentContentFactory
{
    public static DocumentContent AcademicDraft() => new()
    {
        Blocks =
        [
            new DocumentBlock
            {
                Type = DocumentBlockType.Paragraph,
                Text = string.Empty
            }
        ]
    };

    public static DocumentContent FromTemplate(DocumentStructureDefinition definition)
    {
        DocumentDefinitionValidator.Validate(definition);
        var blocks = new List<DocumentBlock>();
        AddSections(definition.Sections, 1, blocks);
        return new DocumentContent { Blocks = blocks };
    }

    private static void AddSections(IEnumerable<DocumentSectionDefinition> sections, int depth, List<DocumentBlock> blocks)
    {
        foreach (var section in sections)
        {
            // Individual protected title-page uploads have a separate lifecycle.
            if (section.Kind == DocumentSectionKind.TitlePage) continue;
            if (section.Kind == DocumentSectionKind.TableOfContents)
            {
                blocks.Add(new DocumentBlock { Type = DocumentBlockType.TableOfContents, Text = string.Empty });
                AddSections(section.Children, depth + 1, blocks);
                continue;
            }
            var type = section.Kind switch
            {
                DocumentSectionKind.Chapter => Enum.Parse<DocumentBlockType>("Heading" + (section.HeadingLevel ?? Math.Min(depth, 9))),
                DocumentSectionKind.Appendix => DocumentBlockType.AppendixTitle,
                _ => DocumentBlockType.StructuralHeading
            };
            blocks.Add(new DocumentBlock { Type = type, Text = section.Title });
            blocks.Add(new DocumentBlock { Type = DocumentBlockType.Paragraph, Text = string.Empty });
            AddSections(section.Children, depth + 1, blocks);
        }
    }
}
