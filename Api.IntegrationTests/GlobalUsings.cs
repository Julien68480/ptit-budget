global using Xunit;

// Les tests d'intégration partagent une seule base Mongo et la vident avant
// chaque test : ils doivent donc tourner l'un après l'autre, jamais en parallèle.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
