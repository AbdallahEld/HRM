namespace HR.Application.ExceptionHandling.Exceptions;

public class NotFoundException : Exception
{
    public NotFoundException(string entityName, object key) : base($"{entityName} with Id = {key} was not found.")
    {

    }

    public NotFoundException(string message) : base(message)
    {

    }
}
