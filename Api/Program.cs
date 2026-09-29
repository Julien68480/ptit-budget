var builder = WebApplication.CreateBuilder(args);

// --- 1. Enregistrement des services ---
builder.Services.AddControllers();            // active les controllers
builder.Services.AddEndpointsApiExplorer();   // permet à Swagger de découvrir les routes
builder.Services.AddSwaggerGen();             // génère la documentation Swagger

var app = builder.Build();

// --- 2. Pipeline de traitement des requêtes ---
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();                         // expose la description JSON de l'API
    app.UseSwaggerUI();                       // expose la page web Swagger
}

app.UseHttpsRedirection();                    // redirige HTTP vers HTTPS
app.MapControllers();                         // construit la table de routage depuis les controllers

app.Run();