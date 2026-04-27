namespace apbd07.exceptions;

public class BadRequestException : Exception
{
    public BadRequestException(string message) : base(message) { }
}