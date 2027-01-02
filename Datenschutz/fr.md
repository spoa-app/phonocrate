# Protection des données

PhonoCrate ne collecte aucune donnée d'utilisation et n'affiche pas de publicité. SPoA.app n'exploite aucun serveur qui reçoit tes données. Les réglages, la collection et les journaux restent sur tes disques.

Pour les fonctions suivantes, PhonoCrate interroge des services tiers. Comme pour toute connexion Internet, ils voient ton adresse IP.

- MusicBrainz : identifiant et table des matières du CD, ou termes de recherche comme l'artiste et le titre, pour trouver les données et la pochette de l'album. Si tu cliques sur « Ajouter à MusicBrainz », ton navigateur s'ouvre et MusicBrainz reçoit les informations remplies sur l'album. Elles ne sont publiées que lorsque tu les envoies là-bas avec ton compte.
- Wikidata : artiste et nom d'un album ou d'un titre, uniquement quand tu cliques sur « Vérifier sur Internet ».
- GnuDB : identifiant et table des matières du CD et ton adresse e-mail, pour trouver les données de l'album. Sans adresse saisie, GnuDB n'est pas interrogé.
- Discogs : code-barres ou artiste et album, seulement si tu as saisi ta propre clé et que MusicBrainz ne trouve rien de sûr. Grâce à la clé, Discogs peut associer les requêtes à ton compte. La clé est enregistrée chiffrée sur ton PC et n'est envoyée qu'à Discogs.
- Bibliothèque nationale allemande (Deutsche Nationalbibliothek) : auteur et titre d'un livre audio, uniquement quand tu cherches les narrateurs. Les mêmes informations sont alors transmises à MusicBrainz et, avec ta clé, à Discogs.
- AcoustID : une empreinte sonore et la durée du titre, seulement si tu cliques sur « Reconnaître au son ». L’empreinte ne permet pas de reconstituer la musique. AcoustID peut rattacher les requêtes à ton compte grâce à la clé. La clé est stockée chiffrée sur ton PC et n’est envoyée qu’à AcoustID. PhonoCrate ne transmet pas ton adresse e-mail à ce service.
- Cover Art Archive (Internet Archive) : identifiant de l'album, pour charger la pochette.
- Google : seulement si tu cliques sur « Chercher des images sur Google ». Ton navigateur s'ouvre alors avec l'artiste et le titre de l'album comme recherche. Si tu glisses une image du navigateur dans le programme, il la charge au besoin depuis son site web.
- Base de données CUETools : table des matières du CD, pour comparer les sommes de contrôle.
- GitHub : pour chercher de nouvelles versions au démarrage, puis toutes les six heures, et les télécharger si tu le souhaites.
- PyPI : pour télécharger ffmpeg si tu le souhaites et en chercher de nouvelles versions.

Scanner les codes-barres : PhonoCrate analyse les images de la caméra et les photos du téléphone uniquement sur ton PC et ne les enregistre pas. Pour le téléphone, le programme ouvre une page dans ton propre réseau, à une adresse aléatoire et seulement tant que la fenêtre est ouverte. Le transfert reste dans ton réseau et n'est pas chiffré. Ensuite, seul le numéro est envoyé à MusicBrainz.

Écoute dans le navigateur : désactivée au départ. Si tu l’actives, PhonoCrate propose ta collection sur ton propre réseau, en lecture seule et uniquement aux appareils que tu as connectés avec le code QR. Pour cela, la page enregistre sur l’appareil un cookie avec une clé aléatoire. Le PC n’en garde que la somme de contrôle, avec le type d’appareil (par exemple « iPhone ») et la date, jusqu’à ce que tu retires l’appareil. Rien ne part sur Internet. La transmission sur le réseau n’est pas chiffrée.

Si tu saisis une adresse e-mail, elle est transmise comme contact à chaque requête aux services musicaux activés. Elle est facultative, seul GnuDB l'exige.

Chaque requête automatique peut être désactivée dans les réglages. Tout le reste n'a lieu que si tu cliques dessus. Les services expliquent dans leur propre politique de confidentialité ce qu'ils font des données.
