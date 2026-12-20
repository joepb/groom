namespace Groom.Core;

public delegate void DiagnosticCallback(DiagnosticSeverity severity, string message, Span span);
