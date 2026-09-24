# CLAUDE.md — ptit-budget

Fichier de contexte lu automatiquement par Claude Code dans ce dépôt. Il décrit le projet, son état actuel et les commandes utiles, pour ne pas avoir à re-expliquer le contexte à chaque session.

## 1. Le projet

Application de gamification familiale : les enfants déclarent des tâches réalisées, les parents les valident et créditent des points, échangeables contre des récompenses dont le prix varie selon l'offre et la demande (bourse dynamique).

- Projet réalisé en solo par Julien Simon, dans le cadre du fil rouge 4.0.3 (UHA 4.0).
- Échéance : fin octobre 2026.
- Acteurs : **Enfant** (profils génériques Enfant A / Enfant B) et **Parent** (validation, régulation).

## 2. Périmètre MVP (strict)

Le MVP est limité à 2 User Stories. Pas d'achats groupés, pas d'interface adaptée aux tout-petits, pas d'interface d'administration CRUD (tâches/récompenses configurées directement en base pour cette version).

### US1 — Déclaration et validation d'une tâche

- *Enfant* : je déclare qu'une tâche est réalisée, pour soumettre sa validation à mes parents et accumuler des points.
- *Parent* : je valide l'exécution d'une tâche déclarée et j'attribue un éventuel bonus, pour créditer le solde de l'enfant de manière sécurisée.

Règles :
- Statuts : `Disponible` → `Verrouillee` (déclarée faite par l'Enfant) → validation/refus par le Parent (gains crédités si validée). Une tâche validée n'est plus modifiable.
- Portée : `Individuelle` (assignée à un enfant, `enfant_id` renseigné) ou `Commune` (premier arrivé, premier servi — se verrouille pour les autres enfants jusqu'à réinitialisation).
- Bonus parental ponctuel : **champ libre laissé au parent, y compris 0/absent** — pas de plage imposée (la contrainte initiale [5-20] a été abandonnée, décision actée et répercutée en page 5 - API).
- Une tâche ayant atteint son nombre maximal d'exécutions (`execution_faite` vs `execution_max`) passe automatiquement en `Desactivee` jusqu'à réinitialisation manuelle par le parent.

Cas d'erreur (tests d'intégration, sans mock) — mécanisme de diagnostic acté : chaque action passe par un `findOneAndUpdate` atomique conditionnel unique ; en cas d'échec (`null`), un `findOne` de diagnostic séparé (lecture seule) détermine la cause précise :

| Cas | Comportement attendu |
| --- | --- |
| Tâche déjà validée, nouvelle tentative de déclaration | Rejet 404, « La tâche est déjà effectuée », aucun changement en BDD |
| Limite d'exécutions déjà atteinte | Rejet 402, « Limite déjà atteinte », aucun changement en BDD |
| Tâche commune déjà déclarée par un autre enfant | Rejet 409, « Cette tâche commune a déjà été déclarée réalisée », solde inchangé |

### US2 — Achat et délivrance d'une récompense

- *Enfant* : j'échange mes points contre une récompense disponible, à un prix qui s'adapte selon l'offre et la demande.
- *Parent* : je valide la délivrance de la récompense achetée et je peux réinitialiser manuellement les stocks.

Règles :
- Condition d'achat : `solde enfant >= prix courant` ET `stock > 0` (vérifié par la requête MongoDB elle-même, pas par une fonction dédiée).
- L'achat débite le solde et décrémente le stock immédiatement, mais reste en attente de délivrance jusqu'à validation du parent.
- Hausse de prix immédiatement après validation : `prix = MIN(prix_max, prix_actuel + taux_augmentation)` — **implémentée et testée** (voir section 6).
- Baisse de prix (routine batch quotidienne) pour toute récompense non achetée depuis `delai_inactivite_jours` : `prix = MAX(prix_min, prix_actuel - taux_diminution)` — **implémentée et testée** (voir section 6).
- Portée : `Individuelle` (prix/stock par enfant, sous-documents `parEnfant`) ou `Commune` (prix/stock à la racine, l'achat par un enfant impacte tous les enfants). Même mécanisme de diagnostic post-échec (402/404/409/422) que pour les tâches.

Cas d'erreur :

| Cas | Comportement attendu |
| --- | --- |
| Achat validé (nominal) | 200 OK, solde débité, stock décrémenté de 1, prix augmenté selon taux_augmentation |
| Solde insuffisant | 422, « Solde insuffisant pour cet achat. », aucun changement en BDD |
| Stock épuisé | 422, « Cette récompense est en rupture de stock pour la période actuelle. », aucun changement en BDD |
| Récompense déjà en cours d'achat par un autre enfant | 409, aucun changement en BDD (code ajouté suite à revue croisée page 5) |
| Achat au prix plafond | 200 OK, le prix ne dépasse jamais prix_max |
| Routine de baisse d'inactivité | 200 OK, le prix ne descend jamais sous prix_min |

## 3. Modèle de données de référence

Source de vérité : page Confluence **6 - BDD**. Résumé des entités C# actuellement implémentées dans `Domain/Entites/` (namespace `Domain.Entites`, enums dans `Domain/Enums.cs`, namespace `Domain`) :

```
Recompense {
  Id, Titre, Type (TypeRecompense: Individuelle | Commune),
  PrixMin, PrixMax, TauxAugmentation, TauxDiminution,
  DelaiInactiviteJours, FrequenceReinitialisationStock (Hebdomadaire|Mensuelle|Illimitee), StockMax,
  Stock?, PrixActuel?, Statut? (StatutRecompense: Disponible|Verrouillee|Desactivee)  // uniquement si Commune
  ParEnfant?: List<EtatRecompenseEnfant>                                              // uniquement si Individuelle
}
// Constructeur privé + fabriques statiques CreerCommune()/CreerIndividuelle() :
// garantit par construction qu'un seul des deux jeux de champs conditionnels est rempli.
// Setters privés sur les champs conditionnels (protection contre modification incohérente après création).

EtatRecompenseEnfant { EnfantId, Stock, PrixActuel, Statut }  // sous-document, un par enfant

Achat { Id, EnfantId, RecompenseId, DateAchat, PrixPaye (figé), Statut (StatutAchat), UpdatedAt? }

Tache {
  Id, Titre, Description, Statut (StatutTache: Disponible|Verrouillee|Desactivee),
  Type (TypeTache: Individuelle | Commune), EnfantId? (uniquement si Individuelle),
  ValeurBase, FrequenceReinitialisation (FrequenceReinitialisationTache: Quotidienne|Hebdomadaire),
  ExecutionMax, ExecutionFaite (int, défaut 0), UpdatedAt?
}
// Même patron que Recompense : constructeur privé + fabriques CreerCommune()/CreerIndividuelle().
// ExecutionFaite reste avec un setter public (incrémenté par du code externe à chaque validation).

Realisation { Id, EnfantId, TacheId, DateDeclaration, Statut (StatutRealisation), GainTotal? (rempli à la validation, ValeurBase + bonus libre), UpdatedAt? }

Enfant { Id, Nom, Prenom, Solde }
Parent { Id, Nom, Prenom }
// Pas d'héritage Utilisateur -> Enfant/Parent en C#, malgré le diagramme UML :
// décision actée en page 6 (MongoDB n'a pas de notion d'héritage entre collections).

Identifiant { Id, Pseudo, Mdp, Role (enum Enfant|Parent), UtilisateurId }
// Référence vers Enfant ou Parent selon Role. Mdp doit stocker un hash (BCrypt/Argon2), jamais en clair —
// point de vigilance pour la couche Infrastructure au moment de l'implémenter (pas encore fait).
```

**Mapping MongoDB** : page 6 documente les noms de champs *snake_case/camelCase mélangés, assumé* (`enfant_id`, `prix_actuel`, mais `dateAchat`, `prixPaye`). Décision : mapping via `[BsonElement("nom_mongo")]` explicite sur chaque propriété (pas de convention globale automatique) — **pas encore fait**, à faire au moment du repository.

## 4. Contraintes techniques imposées

- Backend API : REST en C# / .NET.
- Base de données distante : NoSQL, MongoDB (imposé).
- Base de données locale mobile : persistance embarquée, SQLite pressenti — **non confirmé**, voir section 9.
- Application mobile : React Native.
- Authentification : login (création de compte + connexion), routes sécurisées par token. Structure `Identifiant` posée (section 3), logique non implémentée — prévu étape 9 du fil rouge, pas prioritaire actuellement.
- Conteneurisation : Docker obligatoire pour le backend + MongoDB (2 services). **Fait** (voir section 6).
- CI/CD : pipeline GitLab, au minimum un stage BUILD ; TESTS et PUBLISH en option. **Pas encore fait**.
- Tests : tests d'intégration sans mock, un par critère d'acceptation, avec vérification de l'état final de la BDD. **Pas encore commencés** — viendront après le repository + les routes API (une chaîne complète est nécessaire pour qu'un test d'intégration échoue de façon informative plutôt que par absence d'infrastructure).
- Qualité de code : règles de style intégrées à l'IDE, sauvegardées dans Git.
- Convention de nommage du code retenue : tout en français (classes, méthodes, propriétés en PascalCase), sauf mots-clés techniques universels.

## 5. Architecture du dépôt

### Backend (.NET)

Clean Architecture, .NET 8, 5 projets référencés par `PtitBudget.sln`, à la racine du dépôt (`Domain`, `Domain.Tests`, `Application`, `Infrastructure`, `Api`). C'est déjà l'équivalent d'une architecture hexagonale : `Domain` = cœur métier, `Application` = use cases/ports (interfaces de repository à y placer), `Infrastructure` + `Api` = adapters (sortie et entrée).

| Projet | Rôle | État |
| --- | --- | --- |
| `Domain/Entites/` | Entités métier (voir section 3) | **Fait** — les 8 entités des 2 US sont créées |
| `Domain/Enums.cs` | Enums métier | **Fait** |
| `Domain/ServicePrixRecompense.cs` | Logique pure hausse/baisse de prix (fonctions statiques, sans dépendance) | **Fait**, testé en TDD |
| `Domain.Tests/` | Tests xUnit | **Fait** pour `ServicePrixRecompense` (6 tests : nominal/dépassement/frontière pour hausse et baisse) |
| `Application/` | Cas d'usage / orchestration, interfaces de repository (ports) | Scaffoldé, pas encore implémenté |
| `Infrastructure/` | Implémentations techniques — connexion MongoDB (`DependencyInjection.cs`, lit `MONGODB_URI`) | Scaffoldé (packages NuGet DI ajoutés), repository pas encore implémenté — prochaine étape |
| `Api/` | Point d'entrée ASP.NET Core (minimal API), Swagger, health checks | Pas encore attaqué au-delà du template |

### Mobile (React Native) — à créer

Stack et tooling totalement différents du backend .NET : isolé dans un dossier `mobile/` à la racine du dépôt (même dépôt Git, un seul remote), pour ne pas mélanger la `.sln` et le tooling Metro/npm.

```
mobile/
├── src/
│   ├── domain/      # logique métier côté client si besoin (hexagonale légère)
│   ├── ports/        # interfaces vers l'API backend
│   └── adapters/     # appels HTTP, stockage local (SQLite/AsyncStorage)
```

Convention actée, pas encore appliquée (dossier `mobile/` inexistant à ce stade).

## 6. État actuel du dépôt

- `Domain/Entites/` et `Domain/Enums.cs` : les 8 entités des 2 US complètes et conformes à la page 6 - BDD (voir section 3). Fichiers `Class1.cs` template supprimés.
- `ServicePrixRecompense` (hausse/baisse de prix) implémentée en TDD complet, 6 tests xUnit tous verts.
- `Infrastructure` ne fait pour l'instant que brancher Mongo (`IMongoClient` / `IMongoDatabase` en singleton) sur l'injection de dépendances — pas de repository métier encore écrit.
- `Api` n'expose que l'endpoint de démo `/weatherforecast` (template par défaut) et `/health`.
- Dockerisation complète et fonctionnelle : `Dockerfile` (build multi-stage pour test/prod) + `Dockerfile.dev` (SDK + `dotnet watch`), `docker-compose.yml` (base commune) + overrides `dev`/`test`/`prod`, `Makefile` de raccourcis.
- Aucun pipeline CI/CD trouvé dans le dépôt (pas de `.gitlab-ci.yml`).
- Aucun dossier frontend / mobile (React Native) présent — dépôt backend uniquement à ce stade.
- Authentification (login, token) pas encore implémentée — structure `Identifiant` posée, logique reportée à l'étape 9 du fil rouge.
- Backlog Jira (projet FR403) peuplé pour US1 et US2, avec sous-tâches "Création Class X" closes au fur et à mesure de l'avancement ci-dessus.

## 7. Commandes

### En local, sans Docker

```bash
dotnet restore
dotnet build
dotnet run --project Api
```

Nécessite une variable d'environnement `MONGODB_URI` valide (l'app lève une exception au démarrage sinon) — le plus simple reste de lancer via Docker ci-dessous. Profils de lancement définis dans `Api/Properties/launchSettings.json` (`http` : http://localhost:5266, `https`, `IIS Express`).

### Avec Docker (recommandé — détail dans `DOCKER.md`)

1. Copier chaque `.env.<env>.example` vers `.env.<env>` et renseigner de vraies valeurs (fichiers `.env.<env>` jamais commités).
2. Dev (code monté en direct, rechargement automatique) :
   ```bash
   make up-dev     # ou : docker compose -f docker-compose.yml -f docker-compose.dev.yml --env-file .env.dev up --build
   make down-dev
   make logs-dev
   ```
3. Test (base Mongo `tmpfs`, vierge à chaque lancement) :
   ```bash
   make up-test
   make down-test
   ```
4. Prod (build figé, volume Mongo persistant) :
   ```bash
   make up-prod
   make down-prod   # ne jamais ajouter -v : supprimerait le volume mongo_prod
   make logs-prod
   ```

### Tests

```bash
dotnet test                                  # tous les tests
dotnet test Domain.Tests/Domain.Tests.csproj # uniquement Domain.Tests
dotnet watch test                            # relance automatique à chaque sauvegarde
```

### Une fois l'API lancée

- Swagger (dev uniquement) : `/swagger`
- Health check : `/health`
- Requêtes d'exemple prêtes à l'emploi : `Api/back.http`

## 8. Conventions

- Réponses, commentaires de code et messages de commit en français, sauf éléments techniques universellement anglais (noms de variables, statuts d'API type `PENDING`/`VALIDATED`, mots-clés de langage).
- Style de code C# : voir `.editorconfig` (indentation 4 espaces, interfaces préfixées `I`, encodage utf-8-bom, fins de ligne LF). Propriétés/méthodes en PascalCase.
- **Une branche par US** (convention confirmée avec les formateurs, remplace l'ancienne convention "une branche par tâche") : `FR403-89-us1-validation-tache`, `FR403-94-us2-delivrance-recompense`. Les sous-tâches Jira sont référencées individuellement dans les messages de commit (`FR403-X: ...`), pas dans le nom de la branche.
- Branches de base : `develop` et `main` — seule `main` est présentée en soutenance.
- Dépôt distant : `ssh://git@git.uha4point0.fr:22222/UHA40/fil-rouge-2026/4.0.3/ptit-budget.git`

## 9. Points ouverts (ne pas trancher silencieusement)

- SQLite vs AsyncStorage pour la BDD locale mobile — pas encore tranché.
- Pipeline GitLab CI — pas encore mis en place.
- Valeurs chiffrées du modèle économique (montants de base des tâches, taux_augmentation / taux_diminution, delai_inactivite_jours, stock_max) — non encore définies, config prévue directement en base pour cette version (pas d'admin CRUD).
- Mapping `[BsonElement]` explicite champ par champ — décidé mais pas encore implémenté sur les entités (à faire au moment du repository).
- Repository MongoDB — prochaine étape, structure envisagée : interface (port) côté `Application`, implémentation (adapter) côté `Infrastructure`, injectée via `MongoDbContext` centralisé.

## 10. Documentation

La documentation officielle du projet (cahier des charges, UML, etc.) vit sur Confluence, avec une nomenclature de pages stricte. Ce fichier ne s'y substitue pas ; il sert de mémo technique pour travailler dans ce dépôt.
