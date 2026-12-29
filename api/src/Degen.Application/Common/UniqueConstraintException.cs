using System.Diagnostics.CodeAnalysis;

namespace Degen.Application.Common;

[SuppressMessage(
    "Design",
    "CA1032",
    Justification = "It only ever wraps the database's own exception"
)]
public sealed class UniqueConstraintException(Exception innerException)
    : Exception("A unique constraint was violated.", innerException);
