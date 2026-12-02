using System;
using System.IO;
using System.Xml;
using UnityEditor;
using UnityEngine;

namespace SugarNode.Editor
{
    internal static class EditorText
    {
        private static readonly string LocalizationGroup = typeof(EditorText).Assembly.GetName().Name;

        internal static string Tr(string text) => L10n.Tr(text, LocalizationGroup);

        internal static string ReportError(Exception error)
        {
            Debug.LogException(error);
            return GraphDiagnostic.GetExceptionText(error, Tr) ?? (error switch
            {
                FileNotFoundException missing => string.Format(Tr("File not found: {0}."), missing.FileName),
                UnauthorizedAccessException => Tr("Access denied. Check the file permissions."),
                IOException => Tr("The file could not be read or written. See the Unity Console for details."),
                XmlException malformed => string.Format(Tr("Invalid JSON at line {0}, column {1}."), malformed.LineNumber, malformed.LinePosition),
                _ => Tr("The operation failed. See the Unity Console for details.")
            });
        }
    }
}
