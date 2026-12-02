using System;

namespace SugarNode
{
    internal readonly struct GraphDiagnostic
    {
        private const string ExceptionKey = "SugarNode.GraphDiagnostic";
        private readonly string template;
        private readonly object[] arguments;

        internal GraphDiagnostic(string template, params object[] arguments)
        {
            this.template = template;
            this.arguments = arguments;
        }

        internal string GetText(Func<string, string> translate = null)
        {
            var text = translate == null ? template : translate(template);
            return arguments.Length == 0 ? text : string.Format(text, arguments);
        }

        internal InvalidOperationException AsInvalidOperation() => Attach(new InvalidOperationException(GetText()));
        internal FormatException AsInvalidFormat() => Attach(new FormatException(GetText()));
        internal static InvalidOperationException InvalidOperation(string template, params object[] arguments) =>
            new GraphDiagnostic(template, arguments).AsInvalidOperation();
        internal static FormatException InvalidFormat(string template, params object[] arguments) =>
            new GraphDiagnostic(template, arguments).AsInvalidFormat();

        internal static ArgumentException InvalidArgument(string template, string parameter = null, params object[] arguments)
        {
            var diagnostic = new GraphDiagnostic(template, arguments);
            return diagnostic.Attach(new ArgumentException(diagnostic.GetText(), parameter));
        }

        internal static string GetExceptionText(Exception error, Func<string, string> translate) =>
            error.Data[ExceptionKey] is GraphDiagnostic diagnostic ? diagnostic.GetText(translate) : null;

        private T Attach<T>(T error) where T : Exception
        {
            error.Data[ExceptionKey] = this;
            return error;
        }
    }
}
