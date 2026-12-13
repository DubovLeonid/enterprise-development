var builder = DistributedApplication.CreateBuilder(args);
var mysql = builder.AddMySql("mysql")
    .WithLifetime(ContainerLifetime.Persistent);
var salonDb = mysql.AddDatabase("salon-db");

// Брокер сообщений Kafka с веб-интерфейсом для просмотра топиков
var kafka = builder.AddKafka("salon-kafka")
    .WithKafkaUI();

// Параметры берутся из раздела Parameters в appsettings.json
var kafkaTopic = builder.AddParameter("KafkaTopic");
var kafkaConsumerGroup = builder.AddParameter("KafkaConsumerGroup");
var batchSize = builder.AddParameter("GeneratorBatchSize");
var payloadLimit = builder.AddParameter("GeneratorPayloadLimit");
var waitTime = builder.AddParameter("GeneratorWaitTime");

// Генератор записей: отправляет пачки в топик Kafka
builder.AddProject<Projects.Salon_Generator>("salon-generator")
    .WithEnvironment("Kafka__TopicName", kafkaTopic)
    .WithEnvironment("Generator__BatchSize", batchSize)
    .WithEnvironment("Generator__PayloadLimit", payloadLimit)
    .WithEnvironment("Generator__WaitTime", waitTime)
    .WithReference(kafka)
    .WaitFor(kafka);

// Сервер: читает записи из топика и сохраняет их в базу
var salonApi = builder.AddProject<Projects.Salon_Api>("salon-api")
    .WithEnvironment("Kafka__TopicName", kafkaTopic)
    .WithEnvironment("Kafka__ConsumerGroup", kafkaConsumerGroup)
    .WithReference(salonDb)
    .WithReference(kafka)
    .WithExternalHttpEndpoints()
    .WaitFor(salonDb)
    .WaitFor(kafka);

// Blazor WebAssembly выполняется в браузере и обращается к API по публичному HTTP-адресу.
builder.AddProject<Projects.Salon_Client>("salon-client")
    .WithExternalHttpEndpoints()
    .WaitFor(salonApi);

builder.Build().Run();