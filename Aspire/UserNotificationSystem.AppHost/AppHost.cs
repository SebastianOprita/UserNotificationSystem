var builder = DistributedApplication.CreateBuilder(args);

var storage = builder.AddAzureStorage("storage")
    .RunAsEmulator();

var serviceBus = builder.AddAzureServiceBus("servicebus")
    .RunAsEmulator();
var notificationsQueue = serviceBus.AddServiceBusQueue("notifications");

var sqlServer = builder.AddSqlServer("records-sql");
    //.WithDataVolume();
var recordsDb = sqlServer.AddDatabase("RecordsDb");

builder.AddAzureFunctionsProject<Projects.UserNotificationSystem_Functions>("functions")
    .WithHostStorage(storage)
    .WithReference(notificationsQueue, "ServiceBusConnection")
    .WithReference(serviceBus)
    .WithReference(recordsDb)
    .WaitFor(storage)
    .WaitFor(serviceBus)
    .WaitFor(recordsDb);

builder.Build().Run();
