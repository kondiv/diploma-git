using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static class DocumentSectionStyle
{
    internal static DocumentStyleDefinition Apply(DocumentStyleDefinition style, DocumentPageSetup? setup)
    {
        if (setup is null) return style;
        return style with
        {
            Layout = style.Layout with
            {
                Page = style.Layout.Page with
                {
                    Size = setup.Size,
                    Orientation = setup.Orientation,
                    WidthMm = null,
                    HeightMm = null
                }
            }
        };
    }
}
