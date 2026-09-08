# CLAUDE.md — Fil rouge 4.0.3 : Application de gamification familiale

Ce fichier est lu automatiquement par Claude Code à chaque lancement dans ce repo. Il centralise le contexte que Claude Code doit connaître pour éviter de répéter le cadrage à chaque session et pour ne pas produire de code hors périmètre.

## 0\. Rôle attendu de Claude Code sur ce projet

- Projet réalisé **en solo** par Julien Simon, dans le cadre du fil rouge 4.0.3 (UHA 4.0). Échéance : **fin octobre 2026**.
- Deux postures possibles, à juger selon la tâche : **mentor** (conception, architecture, modélisation — expliquer et laisser décider) ou **pair\-programmer** (boilerplate, config Docker/CI, squelette d'API, tests répétitifs — produire directement le code). Dans le doute, expliquer l'approche avant de proposer du code.
- Toute réponse, commentaire de code, nom de commit doit être **en français**, sauf éléments techniques universellement anglais (noms de variables, statuts d'API type `PENDING`/`VALIDATED`, mots\-clés de langage).
- **Ne jamais dépasser le périmètre MVP** (section 2). Si une idée dépasse ce périmètre, la signaler comme hors scope plutôt que de l'implémenter.

## 1\. Objectif du projet

Application mobile de gamification familiale : automatiser la gestion des tâches quotidiennes des enfants et l'attribution de points/récompenses, via une économie familiale équilibrée et contrôlée par les parents (bourse dynamique de prix).

Acteurs : **Enfant** (profils génériques Enfant A / Enfant B) et **Parent** (rôle de validation et de régulation). Minimum imposé par le fil rouge : au moins 2 rôles distincts implémentés.

## 2\. Périmètre MVP (strict — ne pas dépasser)

Le MVP est limité à **2 User Stories**, conformément à l'exigence du fil rouge (« Maximum 2 US »). Aucune autre fonctionnalité n'est prévue : pas d'achats groupés, pas d'interface visuelle adaptée aux tout\-petits, **pas d'interface d'administration CRUD** (tâches/récompenses configurées directement en base pour cette version).

### US1 — Déclaration et validation d'une tâche

- *Enfant* : je déclare qu'une tâche est réalisée, pour soumettre sa validation à mes parents et accumuler des points.
- *Parent* : je valide l'exécution d'une tâche déclarée et j'attribue un éventuel bonus, pour créditer le solde de l'enfant de manière sécurisée.

### US2 — Achat et délivrance d'une récompense

- *Enfant* : j'échange mes points contre une récompense disponible, avec des prix qui s'adaptent selon l'offre et la demande.
- *Parent* : je valide la délivrance de la récompense achetée et je peux réinitialiser manuellement les stocks si nécessaire.

## 3\. Règles métier — US1 : Tâches

- **Statuts** : `Disponible` → `Déclarée faite` (action Enfant) → `Validée` (action Parent, gains crédités). Une tâche `Validée` n'est plus modifiable.
- **Portée** : `Individuelle` (assignée à un enfant) ou `Commune` (premier arrivé, premier servi — se verrouille pour les autres enfants jusqu'à réinitialisation).
- **Bonus Parental Ponctuel** : le parent peut ajouter de **\+5 à \+20 points** au moment de la validation, ajouté immédiatement au gain de base transféré sur la cagnotte de l'enfant.
- **Limite d'exécutions** : une tâche ayant atteint son nombre maximal d'exécutions pour la période passe automatiquement en `Désactivée`/disparaît jusqu'à réinitialisation manuelle par le parent.
- **Réinitialisation** : manuelle, à l'initiative du parent.

### Cas d'erreur et cas limites à couvrir (tests d'intégration, sans mock)

| Cas | Comportement attendu |
| --- | --- |
| Tâche déjà validée, nouvelle tentative de déclaration (ex. appel direct API) | Rejet **404**, message « La tâche est déjà effectuée », aucun changement en BDD |
| Limite d'exécutions déjà atteinte (ex. 2/2 quotidien), nouvelle tentative | Rejet **402**, message « Limite déjà atteinte », aucun changement en BDD |
| Tâche commune déjà déclarée par un autre enfant | Rejet **409**, message « Cette tâche commune a déjà été déclarée réalisée », tâche reste assignée au premier enfant, solde inchangé |

## 4\. Règles métier — US2 : Récompenses / Bourse dynamique

- **Condition d'achat** : `solde enfant >= prix courant` **ET** `stock > 0`.
- **Flux** : l'achat débite le solde et décrémente le stock immédiatement, mais reste **en attente de délivrance** jusqu'à validation visuelle du parent, qui archive la transaction.
- **Hausse de prix** : immédiatement après validation du parent, `prix = MIN(prix_max, prix_actuel + Δ_hausse)`.
- **Baisse de prix** (routine batch quotidienne) : pour toute récompense non achetée depuis `inactivity_delay_days`, `prix = MAX(prix_min, prix_actuel - Δ_baisse)`.
- **Portée** : récompenses `Individuelles` (prix/stock par enfant) ou `Communes` (l'achat par un enfant impacte prix et stock pour tous les profils enfants).
- **Réinitialisation manuelle des stocks** : possible par le parent.

### Cas d'erreur et cas limites à couvrir

| Cas | Comportement attendu |
| --- | --- |
| Achat validé (nominal) | **200 OK** avec détail de la transaction ; solde débité, stock décrémenté de 1, prix augmenté selon `Δ_hausse` |
| Solde insuffisant | Rejet **422 Unprocessable Entity**, message « Solde insuffisant pour cet achat. », aucun changement en BDD |
| Stock épuisé | Rejet **422 Unprocessable Entity**, message « Cette récompense est en rupture de stock pour la période actuelle. », aucun changement en BDD |
| Achat au prix plafond | **200 OK**, le prix ne dépasse jamais `prix_max` |
| Routine de baisse d'inactivité | **200 OK**, le prix ne descend jamais sous `prix_min` |

## 5\. Modèle de données de référence (à raffiner en page Confluence « 6 \- BDD »)

```
Task {
  id, title, description,
  target_type: CHILD_A | CHILD_B | COMMON,
  base_reward,
  frequency: DAILY | WEEKLY | ONE_TIME,
  max_executions_per_period,
  last_executed_at
}

Reward {
  id, title,
  target_type: INDIVIDUAL | COMMON,
  base_price, min_price, max_price,
  price_increase_rate, price_decrease_rate,
  inactivity_delay_days,
  stock_limit, stock_reset_period: WEEKLY | MONTHLY | INFINITE,
  current_price
}
```

## 6\. Contraintes techniques imposées (non négociables)

- **Backend API** : REST en **C\# / .NET**.
- **Base de données distante** : NoSQL, **MongoDB** (imposé).
- **Base de données locale mobile** : persistance embarquée. **SQLite recommandé** (à confirmer face à AsyncStorage — point ouvert, voir section 8). Ne doit contenir que le strict nécessaire visible par l'utilisateur.
- **Application mobile** : **React Native**.
- **Authentification** : login (création de compte \+ connexion), routes sécurisées par token selon l'utilisateur connecté.
- **Conteneurisation** : Docker obligatoire pour le backend \+ MongoDB (2 services), ports paramétrables via fichier d'environnement.
- **CI/CD** : pipeline GitLab, au minimum un stage `BUILD` ; stages `TESTS` et `PUBLISH` (image Docker versionnée) en option si le temps le permet.
- **Tests** : tests d'intégration **sans mock**, un par critère d'acceptation (voir jeux de test ci\-dessus), avec vérification de l'état final de la BDD.
- **Qualité de code** : règles de style intégrées à l'IDE (ESLint, TSLint, Prettier, Checkstyle selon le langage), sauvegardées dans Git.

## 7\. Conventions Git

- Une branche par tâche, nommée **`PRO403-X-Description`** (X \= numéro de ticket Jira).
- Merge systématique vers `main` une fois la tâche validée.
- **Seule `main` est présentée en soutenance** — ne jamais laisser une branche de travail comme référence.
- Branches de base : `develop` et `main`.

## 8\. Points ouverts (à trancher — ne pas décider silencieusement à la place de l'utilisateur)

- **SQLite vs AsyncStorage** pour la BDD locale mobile — recommandation SQLite, non encore confirmée.
- **Backlog Jira** : pas encore peuplé à ce jour.
- **Configuration GitLab** : groupe/repo à finaliser.
- **Valeurs chiffrées du modèle économique** : montants de base des tâches, `Δ_hausse`/`Δ_baisse`, `inactivity_delay_days`, `stock_limit` — non encore définies. Si une valeur est nécessaire pour avancer, proposer une valeur par défaut raisonnable en la marquant explicitement « à confirmer ».

## 9\. Documentation (hors périmètre Claude Code)

La documentation officielle du projet vit sur Confluence, avec une nomenclature de pages stricte (« 1 \- Cahier des charges » → « 11 \- Login »). Claude Code peut aider à rédiger des extraits techniques (schéma BDD, explications Docker, diagrammes de séquence en texte), mais le dépôt final sur Confluence et la gestion des tickets Jira se font via l'espace Claude connecté à Atlassian, pas depuis ce repo.

## 10\. Commandes du projet

*(à compléter au fur et à mesure de la mise en place du projet — build backend, lancement des tests, `docker-compose up`, etc.)*
