using Application.Interfaces;
using Domain.Entites;
using MongoDB.Driver;

namespace Infrastructure.Repositories;

public class UtilisateurRepository : IUtilisateurRepository
{
    private readonly MongoDbContext _context;

    public UtilisateurRepository(MongoDbContext context)
    {
        _context = context;
    }

    // Collection "utilisateurs" entière : le discriminant "role" renvoie un Parent ou un Enfant.
    public async Task<Utilisateur?> TrouverParPseudo(string pseudo)
        => await _context.Utilisateurs.Find(u => u.Pseudo == pseudo).FirstOrDefaultAsync();
}
