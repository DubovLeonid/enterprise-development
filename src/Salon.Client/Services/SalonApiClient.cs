using Salon.Contracts.Dtos;
using System.Net.Http.Json;
using System.Text.Json;

namespace Salon.Client.Services;

public sealed class SalonApiClient(HttpClient httpClient)
{
    private readonly HttpClient _httpClient = httpClient;

    public Task<List<ClientDto>> GetClientsAsync() => GetListAsync<ClientDto>("api/Clients");
    public Task<List<MasterDto>> GetMastersAsync() => GetListAsync<MasterDto>("api/Masters");
    public Task<List<ServiceDto>> GetServicesAsync() => GetListAsync<ServiceDto>("api/Services");
    public Task<List<AppointmentDto>> GetAppointmentsAsync() => GetListAsync<AppointmentDto>("api/Appointments");

    public Task<ClientDto> CreateClientAsync(CreateClientDto dto) => SendAsync<ClientDto>(HttpMethod.Post, "api/Clients", dto);
    public Task UpdateClientAsync(Guid id, CreateClientDto dto) => SendWithoutResultAsync(HttpMethod.Put, $"api/Clients/{id}", dto);
    public Task DeleteClientAsync(Guid id) => SendWithoutResultAsync(HttpMethod.Delete, $"api/Clients/{id}");

    public Task<MasterDto> CreateMasterAsync(CreateMasterDto dto) => SendAsync<MasterDto>(HttpMethod.Post, "api/Masters", dto);
    public Task UpdateMasterAsync(Guid id, CreateMasterDto dto) => SendWithoutResultAsync(HttpMethod.Put, $"api/Masters/{id}", dto);
    public Task DeleteMasterAsync(Guid id) => SendWithoutResultAsync(HttpMethod.Delete, $"api/Masters/{id}");

    public Task<ServiceDto> CreateServiceAsync(CreateServiceDto dto) => SendAsync<ServiceDto>(HttpMethod.Post, "api/Services", dto);
    public Task UpdateServiceAsync(Guid id, CreateServiceDto dto) => SendWithoutResultAsync(HttpMethod.Put, $"api/Services/{id}", dto);
    public Task DeleteServiceAsync(Guid id) => SendWithoutResultAsync(HttpMethod.Delete, $"api/Services/{id}");

    public Task<AppointmentDto> CreateAppointmentAsync(CreateAppointmentDto dto) => SendAsync<AppointmentDto>(HttpMethod.Post, "api/Appointments", dto);
    public Task UpdateAppointmentAsync(Guid id, CreateAppointmentDto dto) => SendWithoutResultAsync(HttpMethod.Put, $"api/Appointments/{id}", dto);
    public Task DeleteAppointmentAsync(Guid id) => SendWithoutResultAsync(HttpMethod.Delete, $"api/Appointments/{id}");

    public Task<List<ExperiencedMasterDto>> GetExperiencedMastersAsync() => GetListAsync<ExperiencedMasterDto>("api/Analytics/masters-experience");
    public Task<FreeSlotsResponseDto> GetFreeSlotsAsync(Guid masterId) => GetAsync<FreeSlotsResponseDto>($"api/Analytics/free-slots/{masterId}");
    public Task<TopServicesResponseDto> GetTopServicesAsync() => GetAsync<TopServicesResponseDto>("api/Analytics/top-services");
    public Task<RepeatAppointmentsResponseDto> GetRepeatAppointmentsAsync() => GetAsync<RepeatAppointmentsResponseDto>("api/Analytics/repeat-appointments");
    public Task<LoyalClientsResponseDto> GetLoyalClientsAsync() => GetAsync<LoyalClientsResponseDto>("api/Analytics/loyal-clients");

    private async Task<List<T>> GetListAsync<T>(string uri)
    {
        using var response = await _httpClient.GetAsync(uri);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<List<T>>() ?? [];
    }

    private async Task<T> GetAsync<T>(string uri)
    {
        using var response = await _httpClient.GetAsync(uri);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<T>()
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ.");
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string uri, object body)
    {
        using var request = new HttpRequestMessage(method, uri)
        {
            Content = JsonContent.Create(body)
        };
        using var response = await _httpClient.SendAsync(request);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<T>()
            ?? throw new InvalidOperationException("Сервер не вернул созданную запись.");
    }

    private async Task SendWithoutResultAsync(HttpMethod method, string uri, object? body = null)
    {
        using var request = new HttpRequestMessage(method, uri);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        using var response = await _httpClient.SendAsync(request);
        await EnsureSuccessAsync(response);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var details = await response.Content.ReadAsStringAsync();
        var message = response.ReasonPhrase ?? "Ошибка API";

        if (!string.IsNullOrWhiteSpace(details))
        {
            try
            {
                using var doc = JsonDocument.Parse(details);
                var root = doc.RootElement;

               
                if (root.TryGetProperty("detail", out var detail))
                    message = detail.GetString() ?? message;
                else if (root.TryGetProperty("title", out var title))
                    message = title.GetString() ?? message;

               
                if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
                {
                    var messages = new List<string>();
                    foreach (var prop in errors.EnumerateObject())
                    {
                        if (prop.Value.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var err in prop.Value.EnumerateArray())
                            {
                                messages.Add(err.GetString() ?? "");
                            }
                        }
                    }
                    if (messages.Count > 0)
                        message = string.Join("; ", messages);
                }
            }
            catch (JsonException)
            {
                
                message = details;
            }
        }

        throw new HttpRequestException(
            $"Ошибка API ({(int)response.StatusCode}): {message}",
            null,
            response.StatusCode);
    }
}
