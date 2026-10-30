// Создаёт тестовый сторонний DOCX для проверки импорта и сохранения его структуры.
using System.IO.Compression;
using System.Text;

namespace DiplomaGit.UnitTests.Infrastructure.Documents;

internal static class ExternalDocxFixture
{
    // Deliberately contains no DiplomaGit styles or metadata.
    internal static byte[] Create()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            Add(zip, "[Content_Types].xml", """
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                <Default Extension="xml" ContentType="application/xml"/>
                <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
                <Override PartName="/word/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml"/>
                <Override PartName="/word/header1.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.header+xml"/>
                <Override PartName="/word/numbering.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.numbering+xml"/>
                </Types>
                """);
            Add(zip, "_rels/.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                <Relationship Id="doc" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
                </Relationships>
                """);
            Add(zip, "word/_rels/document.xml.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                <Relationship Id="styles" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
                <Relationship Id="header" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/header" Target="header1.xml"/>
                <Relationship Id="numbering" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/numbering" Target="numbering.xml"/>
                </Relationships>
                """);
            Add(zip, "word/styles.xml", """
                <w:styles xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                <w:docDefaults><w:rPrDefault><w:rPr><w:rFonts w:ascii="Calibri"/><w:sz w:val="22"/></w:rPr></w:rPrDefault></w:docDefaults>
                <w:style w:type="paragraph" w:styleId="Base"><w:rPr><w:rFonts w:ascii="Times New Roman"/><w:sz w:val="27"/></w:rPr></w:style>
                <w:style w:type="paragraph" w:styleId="CustomBody"><w:basedOn w:val="Base"/><w:pPr><w:jc w:val="center"/><w:spacing w:before="120" w:after="240" w:line="320" w:lineRule="exact"/></w:pPr></w:style>
                <w:style w:type="paragraph" w:styleId="CustomHeading"><w:basedOn w:val="CustomBody"/><w:pPr><w:outlineLvl w:val="4"/></w:pPr><w:rPr><w:b/></w:rPr></w:style>
                <w:style w:type="character" w:styleId="Code"><w:rPr><w:rFonts w:ascii="Consolas"/><w:sz w:val="20"/><w:i/></w:rPr></w:style>
                </w:styles>
                """);
            Add(zip, "word/numbering.xml", """
                <w:numbering xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                <w:abstractNum w:abstractNumId="42"><w:lvl w:ilvl="0"><w:start w:val="3"/><w:numFmt w:val="decimal"/><w:lvlText w:val="%1)"/></w:lvl></w:abstractNum>
                <w:num w:numId="9"><w:abstractNumId w:val="42"/></w:num>
                </w:numbering>
                """);
            Add(zip, "word/header1.xml", """
                <w:hdr xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:p><w:r><w:t>Не менять колонтитул</w:t></w:r></w:p></w:hdr>
                """);
            Add(zip, "word/document.xml", """
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><w:body>
                <w:p><w:pPr><w:pStyle w:val="CustomBody"/><w:ind w:left="567" w:firstLine="720"/></w:pPr><w:r><w:t>Текст </w:t></w:r><w:r><w:rPr><w:rStyle w:val="Code"/><w:color w:val="AB1234"/></w:rPr><w:t>код</w:t></w:r></w:p>
                <w:p><w:pPr><w:pStyle w:val="CustomHeading"/></w:pPr><w:r><w:t>Чужой заголовок</w:t></w:r></w:p>
                <w:p><w:pPr><w:numPr><w:ilvl w:val="0"/><w:numId w:val="9"/></w:numPr></w:pPr><w:r><w:t>Третий пункт</w:t></w:r></w:p>
                <w:tbl><w:tblPr><w:tblW w:w="4000" w:type="dxa"/></w:tblPr><w:tblGrid><w:gridCol w:w="4000"/></w:tblGrid><w:tr><w:tc><w:tcPr><w:tcW w:w="4000" w:type="dxa"/></w:tcPr><w:p><w:r><w:t>Ячейка</w:t></w:r></w:p></w:tc></w:tr></w:tbl>
                <w:sdt><w:sdtPr><w:tag w:val="external-object"/></w:sdtPr><w:sdtContent><w:p><w:r><w:t>Защищённый объект</w:t></w:r></w:p></w:sdtContent></w:sdt>
                <w:sectPr><w:headerReference w:type="default" r:id="header"/><w:pgSz w:w="12240" w:h="15840"/><w:pgMar w:top="1000" w:right="800" w:bottom="1200" w:left="1600" w:header="500" w:footer="500" w:gutter="0"/></w:sectPr>
                </w:body></w:document>
                """);
        }
        return stream.ToArray();
    }

    internal static void Add(ZipArchive zip, string path, string xml)
    {
        using var writer = new StreamWriter(zip.CreateEntry(path).Open(), Encoding.UTF8);
        writer.Write(xml);
    }
}
