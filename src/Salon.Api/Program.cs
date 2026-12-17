using Confluent.Kafka;
using Salon.Application.Services;
using Microsoft.EntityFrameworkCore;
using Salon.Contracts.Dtos;
using Salon.Contracts.Interfaces;
using Salon.Domain.Interfaces;
using Salon.Domain.Seeds;
using Salon.Infrastructure.EntityFrameworkCore.Context;
using Salon.Infrastructure.EntityFrameworkCore.Repositories;
using Salon.Infrastructure.Kafka;
using Salon.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddControllers();
builder.Services.AddCors(options =>
{
    options.AddPolicy("SalonClient", policy =>
    {
        policy.WithOrigins("http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    options.IncludeXmlComments(xmlPath);
});
builder.AddMySqlDbContext<SalonDbContext>("salon-db");
builder.Services.AddScoped<IClientRepository, EfClientRepository>();
builder.Services.AddScoped<IMasterRepository, EfMasterRepository>();
builder.Services.AddScoped<IServiceRepository, EfServiceRepository>();
builder.Services.AddScoped<IAppointmentRepository, EfAppointmentRepository>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddScoped<IClientService, ClientService>();
builder.Services.AddScoped<IMasterService, MasterService>();
builder.Services.AddScoped<IServiceService, ServiceService>();
builder.Services.AddScoped<IAppointmentService, AppointmentService>();

builder.AddKafkaConsumer<Null, IList<CreateAppointmentDto>>("salon-kafka",
    settings =>
    {
        settings.Config.GroupId = builder.Configuration["Kafka:ConsumerGroup"]
            ?? throw new KeyNotFoundException("В конфигурации не задана группа потребителей Kafka:ConsumerGroup");
        settings.Config.AutoOffsetReset = AutoOffsetReset.Earliest;
        settings.Config.AllowAutoCreateTopics = true;
        settings.Config.EnableAutoCommit = false;
    },
    consumerBuilder => consumerBuilder.SetValueDeserializer(new AppointmentBatchDeserializer()));
builder.Services.AddHostedService<AppointmentKafkaConsumer>();

var app = builder.Build();

app.MapDefaultEndpoints();
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<SalonDbContext>();

    await dbContext.Database.MigrateAsync();

    if (!await dbContext.Clients.AnyAsync())
    {
        var seed = new DataSeed();
        await dbContext.Clients.AddRangeAsync(seed.Clients);
        await dbContext.Masters.AddRangeAsync(seed.Masters);
        await dbContext.Services.AddRangeAsync(seed.Services);
        await dbContext.Appointments.AddRangeAsync(seed.Appointments);
        await dbContext.SaveChangesAsync();
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseCors("SalonClient");
app.UseAuthentication(); 
app.UseAuthorization();
app.MapControllers();

app.Run();