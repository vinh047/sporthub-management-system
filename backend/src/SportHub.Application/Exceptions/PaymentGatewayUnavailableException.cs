namespace SportHub.Application.Exceptions;

public sealed class PaymentGatewayUnavailableException(string message) : Exception(message);
