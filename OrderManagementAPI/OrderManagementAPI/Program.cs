using OrderManagementAPI.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddSingleton<ProductsData>();
builder.Services.AddSingleton<OrdersData>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("WebClient", policy =>
    {
        policy.WithOrigins("https://localhost:7063", "http://localhost:5250")
                .AllowAnyHeader()
                .AllowAnyMethod();
    });
});

var app = builder.Build();

app.UseCors("WebClient");
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
