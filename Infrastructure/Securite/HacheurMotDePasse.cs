using Application.Interfaces;

namespace Infrastructure.Securite;

// Adapter du port IHacheurMotDePasse, basé sur bcrypt (bibliothèque BCrypt.Net-Next).
public class HacheurMotDePasse : IHacheurMotDePasse
{
    // Coût bcrypt : 2^12 tours (environ 0,25 s par hachage). L'OWASP demande au moins 10 ;
    // plus le coût est élevé, plus une attaque par essais successifs est lente.
    private const int Cout = 12;

    public string Hacher(string motDePasse) =>
        BCrypt.Net.BCrypt.HashPassword(motDePasse, Cout);   // le sel est généré et rangé dans le résultat

    public bool Verifier(string hash, string motDePasse) =>
        BCrypt.Net.BCrypt.Verify(motDePasse, hash);         // attention : la bibliothèque prend le mot de passe EN PREMIER
}
