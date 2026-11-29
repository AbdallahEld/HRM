using HR.Application.Shared;
using MediatR;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace HR.Application.Behaviors
{
    public class LoggingBehavior<TRequest, TResponse> (
        ILogger<LoggingBehavior<TRequest, TResponse>> logger) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            var requestName = typeof(TRequest).Name;

            logger.LogInformation("Starting request {requestName}", requestName);

            var timer = Stopwatch.StartNew();

            var response = await next();

            timer.Stop();

            var elapsedMilliseconds = timer.ElapsedMilliseconds;

            if (elapsedMilliseconds > 500)
            {
                logger.LogWarning("Long Running Request: {RequestName} took {ElapsedMilliseconds} ms",
                    requestName, elapsedMilliseconds);
            }

            if (response is ApiResponse baseResponse && !baseResponse.Success)
            {
                logger.LogWarning("Request {RequestName} completed with failure in {ElapsedMilliseconds} ms. Errors: {@Errors}",
                    requestName, elapsedMilliseconds, baseResponse.Errors);
            }
            else
            {
                logger.LogInformation("Completed request {RequestName} successfully in {ElapsedMilliseconds} ms",
                    requestName, elapsedMilliseconds);
            }

            return response;
        }
    }
}
