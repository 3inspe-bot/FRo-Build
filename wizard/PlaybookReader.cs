// Reads an FRo playbook's playbook.conf (the AME playbook XML) into a Book.
// Only the parts FRo Wizard shows are read: the text and the feature pages. The Core
// reads the file again itself for everything else, so this stays small and forgiving.
using System;
using System.Collections.Generic;
using System.Xml;

namespace FRo
{
    static class PlaybookReader
    {
        public static Book Read(string path)
        {
            var doc = new XmlDocument();
            doc.Load(path);
            var root = doc.DocumentElement;
            if (root == null || root.Name != "Playbook")
                throw new Exception("This file is not a playbook (no <Playbook> root).");

            var b = new Book
            {
                Name = Text(root, "Name"),
                Username = Text(root, "Username"),
                Title = Text(root, "Title"),
                ShortDescription = Text(root, "ShortDescription"),
                Description = Text(root, "Description"),
                Details = Text(root, "Details"),
                Version = Text(root, "Version")
            };

            var pagesNode = root["FeaturePages"];
            if (pagesNode != null)
                foreach (XmlNode pn in pagesNode.ChildNodes)
                {
                    if (pn.NodeType != XmlNodeType.Element) continue;
                    var page = ReadPage((XmlElement)pn);
                    if (page != null) b.Pages.Add(page);
                }
            return b;
        }

        static Page ReadPage(XmlElement e)
        {
            string kind;
            switch (e.Name)
            {
                case "CheckboxPage": kind = "Checkbox"; break;
                case "RadioPage": kind = "Radio"; break;
                case "RadioImagePage": kind = "RadioImage"; break;
                default: return null;
            }
            var page = new Page
            {
                Kind = kind,
                DependsOn = Attr(e, "DependsOn"),
                WindowsVersion = Attr(e, "WindowsVersion"),
                DefaultOption = Attr(e, "DefaultOption"),
                TopLine = LineText(e["TopLine"]),
                BottomLine = LineText(e["BottomLine"])
            };
            string req = Attr(e, "IsRequired");
            if (!string.IsNullOrEmpty(req)) page.IsRequired = req.Equals("true", StringComparison.OrdinalIgnoreCase);

            var opts = e["Options"];
            if (opts != null)
                foreach (XmlNode on in opts.ChildNodes)
                {
                    if (on.NodeType != XmlNodeType.Element) continue;
                    var oe = (XmlElement)on;
                    var o = new Opt
                    {
                        Name = Text(oe, "Name"),
                        Text = Text(oe, "Text"),
                        DependsOn = Attr(oe, "DependsOn"),
                        WindowsVersion = Attr(oe, "WindowsVersion")
                    };
                    string chk = Attr(oe, "IsChecked");
                    if (!string.IsNullOrEmpty(chk)) o.IsChecked = chk.Equals("true", StringComparison.OrdinalIgnoreCase);
                    string en = Attr(oe, "IsEnabled");
                    if (!string.IsNullOrEmpty(en)) o.IsEnabled = en.Equals("true", StringComparison.OrdinalIgnoreCase);
                    // RadioImageOption extras (elements, not attributes)
                    o.FileName = Text(oe, "FileName");
                    o.GradientTop = Text(oe, "GradientTopColor");
                    o.GradientBottom = Text(oe, "GradientBottomColor");
                    if (string.IsNullOrEmpty(o.Text)) o.Text = o.Name;
                    page.Options.Add(o);
                }
            return page;
        }

        static string Text(XmlElement parent, string name)
        {
            var n = parent[name];
            return n == null ? null : n.InnerText;
        }
        static string Attr(XmlElement e, string name)
        {
            return e.HasAttribute(name) ? e.GetAttribute(name) : null;
        }
        static string LineText(XmlElement e)
        {
            if (e == null) return null;
            return e.HasAttribute("Text") ? e.GetAttribute("Text") : null;
        }
    }
}
