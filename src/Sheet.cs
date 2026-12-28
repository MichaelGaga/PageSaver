// Writes the list as an Excel file: a name, link, price and picture for every item. An .xlsx is a zip of small XML files.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

public static class Sheet {
    const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main", Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", Pack = "http://schemas.openxmlformats.org/package/2006/relationships";
    const string Top = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n";
    const int Links = 65000, Tall = 62;   // Excel takes 65,530 links on a sheet

    static string X(string s, int max = 32000) {   // text that is safe in the file; Excel cells hold 32,767 letters
        var b = new StringBuilder(); s = s ?? ""; if (s.Length > max) s = s.Substring(0, max);
        for (int i = 0; i < s.Length; i++) {
            char c = s[i];
            if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) { b.Append(c).Append(s[++i]); continue; }
            if (c < ' ' && c != '\n' && c != '\t' || char.IsSurrogate(c) || c >= '\ufffe') continue;
            b.Append(c == '&' ? "&amp;" : c == '<' ? "&lt;" : c == '>' ? "&gt;" : c == '"' ? "&quot;" : c.ToString());
        }
        return b.ToString();
    }
    /// The number in a price, whichever way round the site writes its commas and points.
    public static bool Amount(string price, out double n) {
        n = 0; var m = Regex.Match(price ?? "", @"\d[\d.,\s\u00a0\u202f']*"); if (!m.Success) return false;
        string s = Regex.Replace(m.Value, @"[\s\u00a0\u202f']", "").TrimEnd('.', ',');
        int dot = s.LastIndexOf('.'), comma = s.LastIndexOf(','), cut = Math.Max(dot, comma);
        if (cut >= 0) {
            bool both = dot >= 0 && comma >= 0, many = s.Count(c => c == s[cut]) > 1;
            if (!both && (many || s.Length - cut - 1 == 3)) s = s.Replace(".", "").Replace(",", "");   // 1,299 or 1.299.000
            else s = s.Substring(0, cut).Replace(".", "").Replace(",", "") + "." + s.Substring(cut + 1);
        }
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out n);
    }
    /// How Excel should show the price, with the site's own currency sign.
    static string Format(string price) {
        var m = Regex.Match(price, @"^\s*(\D*?)\s*\d[\d.,\s\u00a0\u202f']*?(\D*)$"); string a = m.Groups[1].Value.Trim(), z = m.Groups[2].Value.Trim(' ', '.', ',', '\u00a0', '\u202f');
        a = a.Replace("\"", ""); z = z.Replace("\"", "");
        double n; Amount(price, out n); string digits = n == Math.Floor(n) && !Regex.IsMatch(price, @"[.,]\d\d\D*$") ? "#,##0" : "#,##0.00";
        return (a == "" ? "" : "\"" + a + (a.Length > 1 && char.IsLetter(a[a.Length - 1]) ? " " : "") + "\"") + digits + (z == "" ? "" : "\" " + z + "\"");
    }
    static string Picture(byte[] b, out int w, out int h) {   // which kind it is, and its size
        w = 160; h = 120; if (b == null || b.Length < 24) return null;
        if (b[0] == 0x89 && b[1] == 'P') { w = b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19]; h = b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23]; return w > 0 && h > 0 ? "png" : null; }
        if (b[0] != 0xff || b[1] != 0xd8) return null;
        for (int i = 2; i + 9 < b.Length && b[i] == 0xff; ) {
            int k = b[i + 1], size = b[i + 2] << 8 | b[i + 3];
            if (k >= 0xc0 && k <= 0xcf && k != 0xc4 && k != 0xc8 && k != 0xcc) { h = b[i + 5] << 8 | b[i + 6]; w = b[i + 7] << 8 | b[i + 8]; break; }
            i += 2 + size;
        }
        return w > 0 && h > 0 ? "jpeg" : null;
    }

    public static void Write(string file, string site, List<Item> items) {
        items = items.Take(1000000).ToList();
        bool pics = items.Any(i => i.Thumb != null), prices = items.Any(i => i.Price != ""), saved = items.Any(i => i.Saved != null), more = items.Any(i => i.More != ""), images = items.Any(i => i.Image != "");
        var cols = new List<string> { "#" }; var wide = new List<double> { 6 };
        Action<bool, string, double> col = (yes, t, w) => { if (yes) { cols.Add(t); wide.Add(w); } };
        col(pics, "Picture", 14); col(true, "Name", 46); col(prices, "Price", 13); col(more, "Details", 52); col(true, "Link", 44); col(saved, "Saved copy", 16); col(images, "Picture link", 36); col(true, "Page", 7);

        var formats = new List<string>(); var links = new StringBuilder(); var rels = new StringBuilder(); int nLinks = 0;
        var draw = new StringBuilder(); var drawRels = new StringBuilder(); var media = new List<KeyValuePair<string, byte[]>>();
        string temp = file + ".part";
        try {
            using (var f = new FileStream(temp, FileMode.Create)) using (var zip = new ZipArchive(f, ZipArchiveMode.Create)) {
                using (var w = new StreamWriter(zip.CreateEntry("xl/worksheets/sheet1.xml", CompressionLevel.Optimal).Open(), new UTF8Encoding(false))) {
                    w.Write(Top + "<worksheet xmlns=\"" + Main + "\" xmlns:r=\"" + Rel + "\"><sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews><sheetFormatPr defaultRowHeight=\"18\"/><cols>");
                    for (int i = 0; i < cols.Count; i++) w.Write("<col min=\"{0}\" max=\"{0}\" width=\"{1}\" customWidth=\"1\"/>", i + 1, wide[i].ToString(CultureInfo.InvariantCulture));
                    w.Write("</cols><sheetData><row r=\"1\" ht=\"24\" customHeight=\"1\">");
                    for (int i = 0; i < cols.Count; i++) w.Write(Cell(i, 1, cols[i], 1));
                    w.Write("</row>");
                    int r = 1;
                    foreach (var it in items) {
                        r++; int c = 0; int pw, ph; string kind = Picture(it.Thumb, out pw, out ph);
                        w.Write("<row r=\"" + r + "\" ht=\"" + (pics ? Tall : 32) + "\" customHeight=\"1\">");
                        w.Write("<c r=\"" + At(c++, r) + "\" s=\"2\"><v>" + it.Number + "</v></c>");
                        if (pics) {
                            if (kind != null) {
                                double k = Math.Min(96.0 / pw, 74.0 / ph); media.Add(new KeyValuePair<string, byte[]>(kind, it.Thumb)); int n = media.Count;
                                draw.Append("<xdr:oneCellAnchor><xdr:from><xdr:col>" + c + "</xdr:col><xdr:colOff>38100</xdr:colOff><xdr:row>" + (r - 1) + "</xdr:row><xdr:rowOff>38100</xdr:rowOff></xdr:from><xdr:ext cx=\"" + (long)(pw * k * 9525) + "\" cy=\"" + (long)(ph * k * 9525) + "\"/><xdr:pic><xdr:nvPicPr><xdr:cNvPr id=\"" + (n + 1) + "\" name=\"Picture " + n + "\" descr=\"" + X(it.Name, 200) + "\"/><xdr:cNvPicPr><a:picLocks noChangeAspect=\"1\"/></xdr:cNvPicPr></xdr:nvPicPr><xdr:blipFill><a:blip r:embed=\"rId" + n + "\"/><a:stretch><a:fillRect/></a:stretch></xdr:blipFill><xdr:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"" + (long)(pw * k * 9525) + "\" cy=\"" + (long)(ph * k * 9525) + "\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></xdr:spPr></xdr:pic><xdr:clientData/></xdr:oneCellAnchor>");
                                drawRels.Append("<Relationship Id=\"rId" + n + "\" Type=\"" + Rel + "/image\" Target=\"../media/image" + n + "." + kind + "\"/>");
                            }
                            c++;
                        }
                        w.Write(Cell(c++, r, it.Name, 3));
                        if (prices) {
                            double n;
                            if (it.Price != "" && Amount(it.Price, out n)) {
                                string how = Format(it.Price); int at = formats.IndexOf(how); if (at < 0 && formats.Count < 200) { at = formats.Count; formats.Add(how); }
                                w.Write(at < 0 ? Cell(c, r, it.Price, 0) : "<c r=\"" + At(c, r) + "\" s=\"" + (5 + at) + "\"><v>" + n.ToString("R", CultureInfo.InvariantCulture) + "</v></c>");
                            } else if (it.Price != "") w.Write(Cell(c, r, it.Price, 0));
                            c++;
                        }
                        if (more) w.Write(Cell(c++, r, it.More, 3));
                        Action<string, string> go = (to, text) => {
                            Uri u; if (to.StartsWith("http", StringComparison.OrdinalIgnoreCase)) to = Uri.TryCreate(to, UriKind.Absolute, out u) ? u.AbsoluteUri : "";
                            bool ok = nLinks < Links && to != "" && to.Length < 2000 && Uri.IsWellFormedUriString(to, UriKind.RelativeOrAbsolute);   // one odd address would make Excel call the file damaged
                            w.Write(Cell(c, r, text, ok ? 4 : 0));
                            if (ok) { nLinks++; links.Append("<hyperlink ref=\"" + At(c, r) + "\" r:id=\"rId" + (nLinks + 1) + "\"/>"); rels.Append("<Relationship Id=\"rId" + (nLinks + 1) + "\" Type=\"" + Rel + "/hyperlink\" Target=\"" + X(to) + "\" TargetMode=\"External\"/>"); }
                        };
                        go(it.Url, it.Url); c++;
                        if (saved) {
                            string mine = it.Saved == null ? null : it.Saved.Html ?? it.Saved.Pdf ?? it.Saved.Pictures.FirstOrDefault();
                            if (mine != null) go(string.Join("/", mine.Split('\\').Select(Uri.EscapeDataString)), "Open"); else if (it.Missed != null) w.Write(Cell(c, r, it.Missed, 3));
                            c++;
                        }
                        if (images) { if (it.Image != "") go(it.Image, it.Image); c++; }
                        w.Write("<c r=\"" + At(c, r) + "\" s=\"2\"><v>" + it.Page + "</v></c></row>");
                    }
                    w.Write("</sheetData><autoFilter ref=\"A1:" + At(cols.Count - 1, r) + "\"/>");
                    if (nLinks > 0) w.Write("<hyperlinks>" + links + "</hyperlinks>");
                    w.Write("<pageMargins left=\"0.5\" right=\"0.5\" top=\"0.5\" bottom=\"0.5\" header=\"0.3\" footer=\"0.3\"/>");
                    if (media.Count > 0) w.Write("<drawing r:id=\"rId1\"/>");
                    w.Write("</worksheet>");
                }
                Action<string, string> put = (name, xml) => { using (var w = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false))) w.Write(Top + xml); };
                put("[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Default Extension=\"png\" ContentType=\"image/png\"/><Default Extension=\"jpeg\" ContentType=\"image/jpeg\"/>"
                    + "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>"
                    + (media.Count > 0 ? "<Override PartName=\"/xl/drawings/drawing1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.drawing+xml\"/>" : "") + "</Types>");
                put("_rels/.rels", "<Relationships xmlns=\"" + Pack + "\"><Relationship Id=\"rId1\" Type=\"" + Rel + "/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                string tab = Regex.Replace(site ?? "", @"[\[\]:*?/\\']", " ").Trim(); if (tab.Length > 31) tab = tab.Substring(0, 31); if (tab == "") tab = "List";
                put("xl/workbook.xml", "<workbook xmlns=\"" + Main + "\" xmlns:r=\"" + Rel + "\"><sheets><sheet name=\"" + X(tab) + "\" sheetId=\"1\" r:id=\"rId1\"/></sheets><definedNames><definedName name=\"_xlnm._FilterDatabase\" localSheetId=\"0\" hidden=\"1\">'" + X(tab) + "'!$A$1:$" + At(cols.Count - 1, 0).TrimEnd('0') + "$" + (items.Count + 1) + "</definedName></definedNames></workbook>");
                put("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"" + Pack + "\"><Relationship Id=\"rId1\" Type=\"" + Rel + "/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"" + Rel + "/styles\" Target=\"styles.xml\"/></Relationships>");
                const string mid = "<alignment vertical=\"center\"/>", wrap = "<alignment vertical=\"center\" wrapText=\"1\"/>";
                put("xl/styles.xml", "<styleSheet xmlns=\"" + Main + "\">" + (formats.Count > 0 ? "<numFmts count=\"" + formats.Count + "\">" + string.Concat(formats.Select((x, i) => "<numFmt numFmtId=\"" + (164 + i) + "\" formatCode=\"" + X(x) + "\"/>")) + "</numFmts>" : "")
                    + "<fonts count=\"3\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><color rgb=\"FFF6F5F1\"/><name val=\"Calibri\"/></font><font><u/><sz val=\"11\"/><color rgb=\"FF0563C1\"/><name val=\"Calibri\"/></font></fonts>"
                    + "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF161616\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>"
                    + "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs><cellXfs count=\"" + (5 + formats.Count) + "\">"
                    + "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyAlignment=\"1\">" + mid + "</xf><xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyAlignment=\"1\">" + mid + "</xf>"
                    + "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyAlignment=\"1\">" + wrap + "</xf><xf numFmtId=\"0\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyAlignment=\"1\">" + mid + "</xf>"
                    + string.Concat(formats.Select((x, i) => "<xf numFmtId=\"" + (164 + i) + "\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyAlignment=\"1\">" + mid + "</xf>"))
                    + "</cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");
                put("xl/worksheets/_rels/sheet1.xml.rels", "<Relationships xmlns=\"" + Pack + "\">" + (media.Count > 0 ? "<Relationship Id=\"rId1\" Type=\"" + Rel + "/drawing\" Target=\"../drawings/drawing1.xml\"/>" : "") + rels + "</Relationships>");
                if (media.Count > 0) {
                    put("xl/drawings/drawing1.xml", "<xdr:wsDr xmlns:xdr=\"http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:r=\"" + Rel + "\">" + draw + "</xdr:wsDr>");
                    put("xl/drawings/_rels/drawing1.xml.rels", "<Relationships xmlns=\"" + Pack + "\">" + drawRels + "</Relationships>");
                    for (int i = 0; i < media.Count; i++) using (var o = zip.CreateEntry("xl/media/image" + (i + 1) + "." + media[i].Key, CompressionLevel.NoCompression).Open()) o.Write(media[i].Value, 0, media[i].Value.Length);
                }
            }
            if (File.Exists(file)) File.Delete(file);   // the one from this same save, before it went on
            File.Move(temp, file);
        } finally { try { File.Delete(temp); } catch (IOException) { } }
    }
    static string At(int col, int row) { string s = ""; for (col++; col > 0; col = (col - 1) / 26) s = (char)('A' + (col - 1) % 26) + s; return s + row; }
    static string Cell(int col, int row, string text, int style) { return "<c r=\"" + At(col, row) + "\" s=\"" + style + "\" t=\"inlineStr\"><is><t xml:space=\"preserve\">" + X(text) + "</t></is></c>"; }
}
