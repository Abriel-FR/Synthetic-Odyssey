# Synthetic Odyssey

Desktop pet idle pour Windows. Abriel-FR, le propriétaire du projet, écrit en français : réponds-lui en français.

## Règle de délégation

But : économiser les tokens du modèle le plus cher. Le Chef est la session principale, sur Opus.

| Travail | Qui |
| --- | --- |
| Collecter : chercher, relever, extraire | `commis` (Haiku) |
| Comprendre du code ou un long document, comparer des sources | `sous-chef` (Sonnet) |
| Réfléchir, concevoir, décider, écrire le code, lancer les commandes, vérifier | Chef (Opus) |

Cette règle est la demande permanente de Abriel-FR d'utiliser ces deux sous-agents, sans lui redemander.

- **Déléguer quand la matière à lire est bien plus longue que la réponse attendue.** Un sous-agent démarre sans contexte et a un coût fixe : pour un court fichier déjà repéré ou une recherche évidente, le Chef le fait lui-même.
- **Donner une mission complète** : la question précise, où chercher, le format de réponse voulu. Le sous-agent ne voit pas la conversation.
- **Regrouper** les questions proches dans une seule mission, et n'envoyer qu'un agent à la fois sur une question.
- **Ne pas refaire leur travail.** Le Chef ouvre seulement les passages cités dont dépend une décision.
- Si le Commis ne suffit pas, passer au Sous-chef ; si le Sous-chef ne suffit pas, le Chef reprend la question.

## Roadmap

`ROADMAP.md` contient les sprints et le backlog. Le lire avant de commencer un travail sur le jeu, et le mettre à jour dans la même pull request que ce travail.
