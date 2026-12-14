// Converts docs/build/src/*.md (a small Markdown subset) into styled .docx files in docs/build/docx.
// Usage: npm install && node make-docx.js
// Supported: front matter (title/subtitle/version), # ## ### headings, paragraphs, **bold**, *italic*, `code`,
// - bullets, 1. numbered lists, pipe tables, ``` code blocks, > notes, --- page break,
// ![caption](relative/path.png) images (PNG or JPEG, path relative to src/), scaled to fit the page with a caption.
const fs = require("fs");
const path = require("path");
const {
  Document, Packer, Paragraph, TextRun, HeadingLevel, Table, TableRow, TableCell, WidthType, ShadingType,
  AlignmentType, LevelFormat, Header, Footer, PageNumber, TableOfContents, BorderStyle, PageBreak, ImageRun,
} = require("docx");

const SRC = path.join(__dirname, "..", "src");
const OUT = path.join(__dirname, "..", "docx");
const FONT = "Arial";
const PAGE_W = 11906, PAGE_H = 16838, MARGIN = 1134;           // A4, 2 cm margins
const CONTENT_W = PAGE_W - 2 * MARGIN;                           // 9638 DXA
const BORDER = { style: BorderStyle.SINGLE, size: 4, color: "B7C0C7" };
const BORDERS = { top: BORDER, bottom: BORDER, left: BORDER, right: BORDER };

function inline(text, base = {}) {
  const runs = [];
  const re = /(\*\*[^*]+\*\*|`[^`]+`|\*[^*\s][^*]*\*)/g;
  let last = 0, m;
  while ((m = re.exec(text))) {
    if (m.index > last) runs.push(new TextRun({ text: text.slice(last, m.index), font: FONT, ...base }));
    const t = m[0];
    if (t.startsWith("**")) runs.push(new TextRun({ text: t.slice(2, -2), bold: true, font: FONT, ...base }));
    else if (t.startsWith("`")) runs.push(new TextRun({ text: t.slice(1, -1), font: "Consolas", ...base, size: (base.size || 21) - 1, shading: { type: ShadingType.CLEAR, fill: "EEF1F3" } }));
    else runs.push(new TextRun({ text: t.slice(1, -1), italics: true, font: FONT, ...base }));
    last = m.index + t.length;
  }
  if (last < text.length) runs.push(new TextRun({ text: text.slice(last), font: FONT, ...base }));
  return runs;
}

function table(rows) {
  const cols = rows[0].length;
  // width heuristic: proportional to the longest cell text per column, clamped
  const weights = Array.from({ length: cols }, (_, c) =>
    Math.min(60, Math.max(8, ...rows.map(r => Math.min(60, (r[c] || "").replace(/[*`]/g, "").length)))));
  const total = weights.reduce((a, b) => a + b, 0);
  let widths = weights.map(w => Math.floor((w / total) * CONTENT_W));
  widths[cols - 1] += CONTENT_W - widths.reduce((a, b) => a + b, 0);
  return new Table({
    width: { size: CONTENT_W, type: WidthType.DXA },
    columnWidths: widths,
    rows: rows.map((r, ri) => new TableRow({
      tableHeader: ri === 0,
      cantSplit: true,
      children: r.map((cell, ci) => new TableCell({
        width: { size: widths[ci], type: WidthType.DXA },
        borders: BORDERS,
        margins: { top: 60, bottom: 60, left: 90, right: 90 },
        shading: ri === 0 ? { type: ShadingType.CLEAR, fill: "0B3C5D" } : (ri % 2 === 0 ? { type: ShadingType.CLEAR, fill: "F4F7F9" } : undefined),
        children: [new Paragraph({ children: inline(cell.trim(), ri === 0 ? { bold: true, color: "FFFFFF", size: 17 } : { size: 17 }) })],
      })),
    })),
  });
}

// Image block: picture scaled to the content width (and at most ~22 cm tall), then an italic caption.
const IMG_MAX_W = Math.floor(CONTENT_W / 1440 * 96);   // DXA -> pixels at 96 dpi
const IMG_MAX_H = 830;
function imageSize(data) {
  if (data[0] === 0x89 && data[1] === 0x50) return { type: "png", w: data.readUInt32BE(16), h: data.readUInt32BE(20) };
  for (let i = 2; i < data.length - 9;) {                // JPEG: find the SOFn marker
    const marker = data[i + 1], len = data.readUInt16BE(i + 2);
    if (marker >= 0xC0 && marker <= 0xC3) return { type: "jpg", h: data.readUInt16BE(i + 5), w: data.readUInt16BE(i + 7) };
    i += 2 + len;
  }
  throw new Error("unsupported image");
}
function image(caption, rel) {
  const file = path.join(SRC, rel);
  if (!fs.existsSync(file)) throw new Error(`image not found: ${rel}`);
  const data = fs.readFileSync(file);
  const { type, w, h } = imageSize(data);
  const scale = Math.min(1, IMG_MAX_W / w, IMG_MAX_H / h);
  return [
    new Paragraph({ alignment: AlignmentType.CENTER, keepNext: true, spacing: { before: 120, after: 60 }, children: [new ImageRun({
      type, data, transformation: { width: Math.round(w * scale), height: Math.round(h * scale) },
      altText: { name: path.basename(rel), title: caption, description: caption },
      outline: { type: "solidFill", solidFillType: "rgb", value: "B7C0C7" },
    })] }),
    new Paragraph({ alignment: AlignmentType.CENTER, spacing: { after: 200 }, children: inline(caption, { size: 18, italics: true, color: "5A6B78" }) }),
  ];
}

function parse(md) {
  const lines = md.replace(/\r/g, "").split("\n");
  const meta = {};
  let i = 0;
  if (lines[0] === "---") {
    i = 1;
    while (i < lines.length && lines[i] !== "---") { const k = lines[i].match(/^(\w+):\s*(.*)$/); if (k) meta[k[1]] = k[2]; i++; }
    i++;
  }
  const body = [];
  let para = [];
  const flush = () => { if (para.length) { body.push(new Paragraph({ spacing: { after: 120, line: 276 }, children: inline(para.join(" "), { size: 21 }) })); para = []; } };
  for (; i < lines.length; i++) {
    const l = lines[i];
    if (/^```/.test(l)) {
      flush();
      const code = []; i++;
      while (i < lines.length && !/^```/.test(lines[i])) code.push(lines[i++]);
      code.forEach(c => body.push(new Paragraph({
        spacing: { after: 0 }, shading: { type: ShadingType.CLEAR, fill: "EEF1F3" }, indent: { left: 120 },
        children: [new TextRun({ text: c || " ", font: "Consolas", size: 18 })],
      })));
      body.push(new Paragraph({ spacing: { after: 120 }, children: [] }));
    } else if (/^\|/.test(l)) {
      flush();
      const rows = [];
      while (i < lines.length && /^\|/.test(lines[i])) {
        if (!/^\|\s*:?-{2,}/.test(lines[i])) rows.push(lines[i].replace(/^\||\|\s*$/g, "").split(/(?<!\\)\|/).map(c => c.replace(/\\\|/g, "|")));
        i++;
      }
      i--;
      const cols = rows[0].length;
      body.push(table(rows.map(r => { const x = r.slice(0, cols); while (x.length < cols) x.push(""); return x; })));
      body.push(new Paragraph({ spacing: { after: 160 }, children: [] }));
    } else if (/^### /.test(l)) { flush(); body.push(new Paragraph({ heading: HeadingLevel.HEADING_3, children: [new TextRun({ text: l.slice(4), font: FONT })] }));
    } else if (/^## /.test(l)) { flush(); body.push(new Paragraph({ heading: HeadingLevel.HEADING_2, children: [new TextRun({ text: l.slice(3), font: FONT })] }));
    } else if (/^# /.test(l)) { flush(); body.push(new Paragraph({ heading: HeadingLevel.HEADING_1, children: [new TextRun({ text: l.slice(2), font: FONT })] }));
    } else if (/^\s*[-*] /.test(l)) {
      flush();
      const lvl = Math.min(1, Math.floor((l.match(/^\s*/)[0].length) / 2));
      body.push(new Paragraph({ numbering: { reference: "bullets", level: lvl }, spacing: { after: 60 }, children: inline(l.replace(/^\s*[-*] /, ""), { size: 21 }) }));
    } else if (/^\d+\. /.test(l)) {
      flush();
      body.push(new Paragraph({ numbering: { reference: "numbers", level: 0 }, spacing: { after: 60 }, children: inline(l.replace(/^\d+\. /, ""), { size: 21 }) }));
    } else if (/^> /.test(l)) {
      flush();
      body.push(new Paragraph({
        spacing: { after: 120 }, indent: { left: 200 },
        border: { left: { style: BorderStyle.SINGLE, size: 18, color: "0B3C5D", space: 8 } },
        shading: { type: ShadingType.CLEAR, fill: "EAF1F6" },
        children: inline(l.slice(2), { size: 20 }),
      }));
    } else if (/^!\[[^\]]*\]\([^)]+\)\s*$/.test(l)) {
      flush();
      const m = l.match(/^!\[([^\]]*)\]\(([^)]+)\)/);
      body.push(...image(m[1], decodeURI(m[2])));
    } else if (/^---\s*$/.test(l)) { flush(); body.push(new Paragraph({ children: [new PageBreak()] }));
    } else if (l.trim() === "") { flush();
    } else para.push(l.trim());
  }
  flush();
  return { meta, body };
}

function build(file) {
  const md = fs.readFileSync(path.join(SRC, file), "utf8");
  const { meta, body } = parse(md);
  const title = meta.title || file;
  const cover = [
    new Paragraph({ spacing: { before: 2400, after: 120 }, children: [new TextRun({ text: "ANDtr Medical Device Safety and Recall Notice Platform", font: FONT, size: 24, color: "5A6B78" })] }),
    new Paragraph({ spacing: { after: 240 }, children: [new TextRun({ text: title, font: FONT, size: 52, bold: true, color: "0B3C5D" })] }),
    new Paragraph({ spacing: { after: 600 }, children: [new TextRun({ text: meta.subtitle || "", font: FONT, size: 26, color: "333333" })] }),
    table([
      ["Item", "Detail"],
      ["Project", "Team 1 coursework application (MOD003263 Software Engineering)"],
      ["Version", meta.version || "1.0"],
      ["Date", meta.date || "12 November 2026"],
      ["Status", meta.status || "Working draft generated from the repository state; review before submission"],
      ["Source of truth", "Repository `Aplication/Team-1`, branch `w7`"],
    ]),
    new Paragraph({ children: [new PageBreak()] }),
    new Paragraph({ heading: HeadingLevel.HEADING_1, children: [new TextRun({ text: "Contents", font: FONT })] }),
    new TableOfContents("Contents", { hyperlink: true, headingStyleRange: "1-3" }),
    new Paragraph({ children: [new PageBreak()] }),
  ];
  const H = (size, before) => ({ run: { font: FONT, size, bold: true, color: "0B3C5D" }, paragraph: { spacing: { before, after: 120 }, keepNext: true } });
  const doc = new Document({
    creator: "ANDtr Team 1", title, description: meta.subtitle || title,
    features: { updateFields: true },
    styles: {
      default: { document: { run: { font: FONT, size: 21 } } },
      paragraphStyles: [
        { id: "Heading1", name: "Heading 1", basedOn: "Normal", next: "Normal", quickFormat: true, ...H(32, 360), paragraph: { spacing: { before: 360, after: 160 }, keepNext: true, outlineLevel: 0 } },
        { id: "Heading2", name: "Heading 2", basedOn: "Normal", next: "Normal", quickFormat: true, ...H(26, 280), paragraph: { spacing: { before: 280, after: 120 }, keepNext: true, outlineLevel: 1 } },
        { id: "Heading3", name: "Heading 3", basedOn: "Normal", next: "Normal", quickFormat: true, ...H(23, 200), paragraph: { spacing: { before: 200, after: 100 }, keepNext: true, outlineLevel: 2 } },
      ],
    },
    numbering: {
      config: [
        { reference: "bullets", levels: [
          { level: 0, format: LevelFormat.BULLET, text: "•", alignment: AlignmentType.LEFT, style: { paragraph: { indent: { left: 540, hanging: 270 } } } },
          { level: 1, format: LevelFormat.BULLET, text: "–", alignment: AlignmentType.LEFT, style: { paragraph: { indent: { left: 1000, hanging: 270 } } } } ] },
        { reference: "numbers", levels: [{ level: 0, format: LevelFormat.DECIMAL, text: "%1.", alignment: AlignmentType.LEFT, style: { paragraph: { indent: { left: 540, hanging: 360 } } } }] },
      ],
    },
    sections: [{
      properties: { page: { size: { width: PAGE_W, height: PAGE_H }, margin: { top: MARGIN, bottom: MARGIN, left: MARGIN, right: MARGIN } } },
      headers: { default: new Header({ children: [new Paragraph({ border: { bottom: { style: BorderStyle.SINGLE, size: 6, color: "B7C0C7", space: 4 } }, children: [new TextRun({ text: `ANDtr Recall Platform  |  ${title}`, font: FONT, size: 16, color: "5A6B78" })] })] }) },
      footers: { default: new Footer({ children: [new Paragraph({ alignment: AlignmentType.CENTER, children: [new TextRun({ text: "Page ", font: FONT, size: 16, color: "5A6B78" }), new TextRun({ children: [PageNumber.CURRENT], font: FONT, size: 16, color: "5A6B78" }), new TextRun({ text: " of ", font: FONT, size: 16, color: "5A6B78" }), new TextRun({ children: [PageNumber.TOTAL_PAGES], font: FONT, size: 16, color: "5A6B78" })] })] }) },
      children: [...cover, ...body],
    }],
  });
  return Packer.toBuffer(doc).then(buf => {
    const out = path.join(OUT, file.replace(/\.md$/, ".docx"));
    fs.writeFileSync(out, buf);
    console.log("wrote", path.basename(out), buf.length, "bytes");
  });
}

(async () => {
  fs.mkdirSync(OUT, { recursive: true });
  const only = process.argv[2];
  for (const f of fs.readdirSync(SRC).filter(f => f.endsWith(".md") && (!only || f.includes(only))).sort()) await build(f);
})();
