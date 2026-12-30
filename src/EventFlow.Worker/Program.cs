using EventFlow.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddEventFlowDelivery(builder.Configuration);

var host = builder.Build();
host.Run();
