<img src="logo.svg" alt="" width="128">

# Dubbing Actors

Une extension Jellyfin qui affiche les comédiens de doublage français des films et séries doublés en français, dans leur propre section « Voix françaises ».

![Matrix dans Jellyfin : la rangée des acteurs, puis une rangée « Voix françaises » avec le nom de chaque comédien de doublage](docs/images/voix-francaises.png)

*Serveur de test sans accès aux images : personne n'a donc de photo ici.*

## Ce qu'elle fait

- Ajoute les voix uniquement aux films et séries **dont la langue d'origine n'est pas le français** et qui ont une **piste audio française**.
- Lit les crédits sur Wikipédia en français, pour les films en prises de vues réelles comme pour l'animation. Seul le doublage réalisé en France est pris en compte, pas celui du Québec.
- Si un film n'a pas d'article en français, cherche ses voix dans les articles des comédiens de doublage. La liste peut alors être partielle.
- Indique qui double qui : *Jean-Pierre Michaël, Neo (voix de Keanu Reeves)*, dans le même ordre que les acteurs.
- S'exécute quand Jellyfin ajoute ou actualise un média, et une fois par jour pour toute la médiathèque.
- Reprend le style des cartes d'acteurs du thème [SleekFin](https://github.com/varunaditya-plus/SleekFin) quand il est installé.
- Liste dans ses réglages ce qui a été recherché, ce qui est en cours et ce qui est en attente. La liste se trie, se groupe et se filtre ; chaque ligne mène à l'article de Wikipédia consulté et permet de relancer la recherche :

![La page de réglages pendant une recherche](docs/images/settings.png)

## Installation

Jellyfin **12** est requis.

1. Dans le tableau de bord, ouvrez la gestion des dépôts d'extensions et ajoutez
   `https://raw.githubusercontent.com/tholeb/jellyfin-plugin-dubbing-actors/master/manifest.json`
2. Installez **Dubbing Actors** depuis le catalogue, puis redémarrez Jellyfin.
3. Pour compléter tout de suite votre médiathèque, lancez la tâche planifiée **Rechercher les voix françaises**.

Vous venez de la version 0.0.0.1 ? Désinstallez-la d'abord : elle a été publiée sous un autre identifiant. Les voix qu'elle a ajoutées restent dans la rangée des acteurs jusqu'à ce que vous actualisiez les métadonnées du film avec « Remplacer toutes les métadonnées ».

## Bon à savoir

- **Autres applications.** Le titre de la section n'existe que dans le client web. Ailleurs, les voix sont de simples invités vedettes.
- **Les fichiers de Jellyfin ne sont pas modifiés.** L'extension ajoute un script à la page web au moment où elle est servie. Si une mise à jour de Jellyfin l'empêche de fonctionner, les voix reviennent sous « Invités vedettes ». Vous pouvez aussi désactiver le titre dans les réglages de l'extension.
- **Vrais invités.** Si un média a à la fois des invités vedettes et des voix, la rangée garde le titre de Jellyfin.
- **Photos.** Un comédien de doublage n'a une photo que si Jellyfin le connaît déjà.
- **Première exécution.** Wikipédia limite le rythme des requêtes : une grande médiathèque prend donc du temps. Le journal indique quand l'extension attend.
- **Voix manquantes ou erronées.** Le plus souvent, l'article de Wikipédia ne les contient pas. Ouvrez l'article depuis les réglages, corrigez-le, puis cliquez sur « Rechercher à nouveau ».

## Développement

Il faut le SDK .NET 10, et Node 22 ou plus récent pour les tests web. Le code, les commentaires et les journaux sont en anglais.

```bash
dotnet test
```

```bash
cd tests/web && npm ci && npm test
```

| Dossier | Rôle |
|---|---|
| `Voices/` | Trouve les voix et les transforme en personnes Jellyfin |
| `Sync/` | Décide quand agir, et n'écrit que ce qui a changé |
| `Web/` | Le script de la section, son ajout à la page et la page de réglages |

Le [document de conception](docs/superpowers/specs/2026-12-29-french-voices-design.md) (en anglais) explique les choix et le vocabulaire.

## Licence

[GPL-3.0](LICENSE)
