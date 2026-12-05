namespace Expenses.Application.Common;

public class NotFoundException(string message) : Exception(message);

public class ConflictException(string message) : Exception(message);

public class ForbiddenException(string message) : Exception(message);

public class BusinessRuleException(string message) : Exception(message);

// Dış servis (ör. TCMB) yanıt vermediğinde: 503.
public class ExternalServiceException(string message) : Exception(message);
