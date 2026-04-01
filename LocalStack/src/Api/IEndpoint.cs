namespace LocalStack.src.Api
{
    public interface IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder builder);
    }

    public static class MappingExtensions
    {
        public static void MapEndpoints(this IEndpointRouteBuilder builder)
        {
            var endpointType = typeof(IEndpoint);

            var endpoints = endpointType.Assembly
                .GetTypes()
                .Where(t => endpointType.IsAssignableFrom(t) && t is { IsInterface: false, IsAbstract: false })
                .ToList();

            foreach (var type in endpoints)
            {
                var instance = (IEndpoint)Activator.CreateInstance(type)!;
                instance.MapEndpoint(builder);
            }
        }
    }
}