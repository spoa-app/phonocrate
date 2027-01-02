# PhonoCrate 0.58.0

Enregistre les CD audio sous Windows 10 et 11 (64 bits) en FLAC, en MP3 ou dans les deux formats, avec les tags, les pochettes et les noms de fichiers de ton choix. L'onglet **DVD** sauvegarde les DVD.

## Pour commencer

1. Télécharge `PhonoCrate-…-Setup.exe` depuis la [page des versions](https://github.com/spoa-app/phonocrate/releases/latest) et lance-le. Les droits d'administrateur ne sont pas nécessaires. Si tu préfères ne rien installer, extrais plutôt le fichier ZIP et double-clique sur `PhonoCrate.exe`.
2. Si Windows affiche « Windows a protégé votre ordinateur », clique sur **Informations complémentaires**, puis sur **Exécuter quand même**. Ce message apparaît parce que le programme n'est pas signé. La somme de contrôle (SHA-256) sur la page des versions montre si le téléchargement est authentique.
3. Choisis les dossiers et les formats dans **Réglages**. Par défaut, FLAC et MP3 vont dans `PhonoCrate`, dans ton dossier de musique.
4. Insère un CD audio.

## Installer, mettre à jour, supprimer

Le programme d'installation place PhonoCrate dans `%LOCALAPPDATA%\Programs\PhonoCrate` pour ton compte Windows, avec une entrée dans le menu Démarrer et, si tu le souhaites, sur le bureau. Laisse-le là : dans des dossiers comme `C:\Program Files`, la mise à jour intégrée ne peut rien remplacer.

- **Mettre à jour à la main :** lance le programme d'installation de la nouvelle version. Il reconnaît l'installation existante et ne remplace que le programme. Si PhonoCrate est encore ouvert, il propose de le fermer.
- **Tu utilisais le ZIP :** le programme d'installation trouve cette copie et propose de la remplacer. Les raccourcis, le démarrage automatique et les réglages suivent, les anciens fichiers du programme sont supprimés, tes propres fichiers dans le dossier restent. Si elle se trouve sous `C:\Program Files`, Windows demande une fois les droits d'administrateur.
- **Supprimer :** dans les paramètres de Windows, sous Applications. Les réglages, la collection et la musique restent.

## Langue

Le programme existe en 48 langues : les 24 langues officielles de l'UE, ainsi que le romanche, le suisse allemand, le norvégien, l'ukrainien, le turc, l'arabe, l'hébreu, le japonais, l'afrikaans, l'islandais, le luxembourgeois, le catalan, le gallois, l'albanais, le serbe, le macédonien, le chinois simplifié, le coréen, l'hindi, le russe, le persan, le vietnamien, l'indonésien et le filipino. En arabe, en hébreu et en persan, les fenêtres vont de droite à gauche. Le programme d'installation propose la langue de Windows, et tu peux y en choisir une autre. Sans installation, le programme suit Windows ; si la langue n'est pas disponible, il utilise l'anglais. Tu peux la changer dans Réglages, Sortie, tout en haut. Le programme redémarre ensuite.

Si une traduction sonne faux, tu peux l'améliorer toi-même : **Ouvrir les fichiers de langue**, à côté du choix de la langue, montre le dossier prévu, avec un modèle de tous les textes et une courte explication. Tu peux aussi y ajouter une nouvelle langue. Ce mode d'emploi existe en français, allemand, anglais, espagnol, italien, portugais et maltais ; dans toutes les autres langues, c'est la version anglaise qui s'ouvre. Tu le trouves dans le fichier ZIP et dans Réglages, Aide et infos, **Ouvrir le mode d'emploi** ; le bouton l'affiche dans le navigateur. « Nouveautés » n'existe qu'en allemand. Les paramètres comme `{titel}` et les dossiers « Alte Fassungen » (anciennes versions) et « PhonoCrate-Protokolle » (journaux) portent le même nom dans toutes les langues, pour qu'une collection reste cohérente après un changement de langue.

## Essayer sans CD

Dans l'invite de commandes, dans le dossier du programme :

- `PhonoCrate.exe --demo` simule un CD connu.
- `PhonoCrate.exe --demo-unbekannt` simule un CD inconnu. Saisis par exemple « Die Demoband » comme artiste.

La démo enregistre de vrais fichiers dans le dossier des CD extraits et utilise des données inventées.

## Ce qui se passe à l'insertion d'un CD

- **Correspondance claire :** le programme charge les données et la pochette, enregistre tout et éjecte le CD. Tu peux alors insérer le suivant. Après l’éjection, le dernier CD lu reste affiché jusqu’à ce que tu en insères un nouveau. Tu peux ainsi corriger tout de suite : change l’artiste, l’album, le numéro de CD ou les titres, ou cherche sur Internet, puis **Écrire les tags**. Cela modifie les tags, les noms de fichiers et le dossier. Tant que quelque chose n’est pas enregistré, le CD suivant attend. Pour désactiver : Réglages, **Lecteur**.
- **Aucune correspondance, ou aucune certaine :** rien n'est enregistré. Le programme émet un son. Saisis l'artiste et/ou l'album et appuie sur Entrée. Si un album correspond par le nombre et la durée des titres, la suite est automatique. Sinon, choisis la bonne édition dans la liste et clique sur **Enregistrer**.
- **Code-barres au lieu du nom :** tape le numéro sous le code-barres dans le champ **Code-barres** et appuie sur Entrée. Un lecteur à main qui fonctionne comme un clavier convient aussi, même si le curseur se trouve dans artiste ou album. La recherche passe par MusicBrainz. Le code-barres n'y est pas indiqué pour tous les CD ; cherche alors par nom.
- **Scanner le code-barres :** **Scanner**, à côté du champ, ouvre une fenêtre avec deux possibilités. **Webcam :** tiens le dos du boîtier devant elle ; la fenêtre se ferme dès que le numéro est reconnu. **Téléphone :** scanne le code QR avec l'application appareil photo et photographie le code-barres sur la page qui s'ouvre. La fenêtre reste ouverte pour les CD suivants. Il n'y a rien à installer, mais le PC et le téléphone doivent être sur le même Wi-Fi. Si le pare-feu Windows demande, autorise les réseaux privés. Les images sont analysées uniquement sur ton PC et ne sont pas enregistrées.
- **Discogs comme seconde source :** si MusicBrainz ne trouve rien de sûr pour un code-barres ou un nom, le programme interroge Discogs. Il te faut un compte gratuit là-bas et ta propre clé : **Réglages > Données > Obtenir la clé**, clique sur “Generate new token” chez Discogs et colle-la. Pas besoin d'y créer une application. Sans clé ou si la case n’est pas cochée, Discogs reste désactivé. Seules les données d'album viennent de là, pas les pochettes. Un lien au-dessus de la liste des titres indique quand les données viennent de Discogs.
- **Introuvable :** saisis les titres à la main et clique sur **Enregistrer**. Si MusicBrainz ne connaît pas encore le CD, **Ajouter à MusicBrainz** apparaît : le navigateur s'ouvre avec les informations remplies, tu les vérifies et tu les envoies là-bas toi-même avec un compte gratuit. Uniquement des CD originaux achetés, pas de CD gravés ni de copies, et seulement des informations de la pochette ou du CD. Regarde d'abord si l'album y est déjà. Si MusicBrainz ne répond pas, la fenêtre propose **Vérifier à nouveau**. Dès que tu modifies quelque chose, la ligne **Édition** disparaît. **Réafficher les résultats** la ramène, ta saisie y figure sous **Mes propres données**. Si la pochette manque, **Chercher une pochette** ouvre Cover Art Archive et Google Images avec tes données. Ou glisse une image du navigateur ou de l'Explorateur sur la zone de la pochette, **Ctrl+V** marche aussi. **Recadrer** en fait un carré sans bords ; dans la collection, c'est dans la grande pochette et sous **Modifier**.
- **Erreurs de lecture :** le CD reste dans le lecteur, et le titre concerné est signalé dans la liste des titres et dans le journal. L'album apparaît ensuite dans la liste **À compléter**. Si le lecteur bloque cinq minutes au total sur un titre, il passe au suivant. **Éjecter** fonctionne aussi pendant la lecture et l'annule.
- **Protection contre la copie :** à partir de l'an 2000, il y a eu des CD dont la table des matières est volontairement fausse. Le programme les signale et ne les lit pas. Si un CD ou un DVD est illisible, une fenêtre s’ouvre avec la raison et le bouton **Éjecter**. Elle n’arrête rien et ne prend pas le clavier aux autres programmes. Tu la désactives dans les réglages, onglet du lecteur.
- **Titres cachés :** certains CD ont, avant la première chanson, de la musique qu'aucun lecteur n'affiche. Le programme la cherche et l'enregistre comme titre 0. Tous les lecteurs ne savent pas lire cet endroit. Si tu décoches ce titre, il ne sera pas compté comme manquant.
- **Vieux CD avec préaccentuation :** certains CD, surtout des années quatre-vingt, ont des aigus renforcés que seules les platines CD rabaissent. Le programme le détecte et le corrige à l'enregistrement. La comparaison se fait avant, avec les données inchangées.
- **Clips :** certains CD de musique contiennent aussi des vidéos. Le programme les enregistre à côté de la musique, en version originale, en MP4 ou les deux. Tu peux d’abord changer le nom, et la collection permet de regarder la vidéo. Cela se règle dans les réglages, onglet de sortie. MP4 a besoin de ffmpeg.

Dans Réglages, Lecteur, tu peux désactiver l'enregistrement automatique. Tu peux aussi y choisir d'enregistrer les CD inconnus sans question, pour les taguer plus tard.

À l'insertion d'un disque, la fenêtre principale passe à l'onglet **CD** ou **DVD**, tant que rien n'est en cours ni non enregistré dans l'autre. Cela et les deux derniers points se désactivent aussi dans Réglages, Lecteur.

## Beaucoup de CD à la suite : le mode série

Coche **Mode série** en haut de la fenêtre principale. Le programme lit alors chaque CD sans poser de question et l'éjecte, même si quelque chose n'est pas clair. À l'activation, le tiroir s'ouvre s'il n'y a pas de CD dans le lecteur. Le mode reste actif jusqu'à ce que tu le désactives.

Les CD à revoir sont réunis dans la liste **À compléter**. Le bouton apparaît dès qu'elle contient quelque chose :

- **Artiste et titre manquants :** la musique est déjà enregistrée, pour l'instant sous « Artiste inconnu ». Clique sur **Compléter les données**, cherche l'album et clique sur **Écrire les tags**. Les fichiers et les dossiers prennent alors les bons noms. Tu n'as pas besoin du CD.
- **Titres incertains :** nettoie le CD et insère-le de nouveau. Le programme le reconnaît et ne relit que ces titres.

Les albums terminés disparaissent d'eux-mêmes. La liste fonctionne aussi sans le mode série et se trouve dans `nacharbeiten.json`, à côté des réglages.

Si le programme ne peut pas écrire, par exemple parce que le disque est plein, le CD reste dans le lecteur et la série s'arrête.

## Collection

Les artistes sont à gauche, leurs albums à côté ; l'album choisi avec sa pochette et ses titres est à droite, ou en dessous dans une fenêtre étroite. Si plusieurs albums sont sélectionnés, les titres de tous ces albums s'affichent à droite, les uns sous les autres. Les boutons du bas valent pour les albums sélectionnés ou, si tu sélectionnes des titres à droite, seulement pour ceux-ci. Tout ce qui concerne la collection entière se trouve sous **Autres actions** : Importer l'ancienne musique, Transférer vers le lecteur, Comparer les doublons, Compléter les pochettes, Exporter la liste. Au-dessus de la liste, tu choisis l'ordre : **Par artiste**, **Par titre d'album** ou **Par année**.

Clique sur un artiste à gauche pour ne voir que ses albums, ou sur **Tous les artistes** pour tout revoir. Au-dessus de la liste, tu peux passer aux **Compositeurs**, par exemple pour le classique. Le programme le retient pour chaque catégorie. Les albums sans cette indication se trouvent sous **Sans compositeur** ; ajoute-la avec **Modifier**, même pour plusieurs albums à la fois. Pour ne voir que les albums, choisis en haut à droite **Albums** au lieu de **Artistes et albums**. La collection s'ouvrira de la même façon la prochaine fois.

La collection est une fenêtre à part, avec sa propre place dans la barre des tâches. Si tu fermes la fenêtre principale, la collection reste ouverte et la musique continue. **Afficher la fenêtre principale**, parmi les autres actions, la fait revenir, tout comme l'insertion d'un CD ou d'un DVD. Le programme se termine quand les deux fenêtres sont fermées. Tu changes cela dans les réglages, premier onglet, avec **Collection dans sa propre fenêtre**. Avec **Ouvrir la collection au démarrage**, elle est là tout de suite. Tu ouvres les **réglages** ici avec la roue dentée en haut à droite, comme dans la fenêtre principale.

Le bouton **Collection** montre tous les CD du dossier de la collection. La recherche trouve aussi des parties de mots dans le titre, l'artiste, l'album, le genre et l'année. Plusieurs mots affinent la recherche, les accents ne comptent pas. Tu peux aussi limiter les années et passer de **Albums** à **Titres seuls**. Le choix **Tous les CD** sous la recherche montre ce qui manque et pour combien de CD. Choisis une entrée pour n'afficher que ceux-là, **Tout sélectionner** puis **Modifier** les change en une fois :

- **Sans pochette :** il n'y a d'image ni dans le dossier ni dans la musique.
- **Incomplets :** des fichiers musicaux manquent.
- **En double :** le même CD ou le même album est présent plusieurs fois. C'est toi qui décides de leur sort, voir plus bas.
- **Sans année**, **Sans genre :** l'indication manque à l'album.
- **Sans données :** l'artiste et les titres manquent encore.
- **Lecture incertaine :** au moins un titre n'a pas pu être lu de façon fiable ou diffère de toutes les copies connues.
- **Avec perte :** ces albums n'existent qu'en MP3 ou dans un format semblable.
- **Qualité faible :** au moins un titre est si comprimé que cela s'entend.

Chaque album et chaque titre affichent leur qualité, de **original confirmé** (d'autres personnes ont lu les mêmes données sur le même CD) à **faible**, en passant par **sans perte**, **très bonne** et **bonne**, avec le format et le débit. Passe la souris sur un album pour la voir titre par titre. Le programme lit pour cela les données techniques du fichier : il ne peut pas savoir si un fichier FLAC était autrefois un MP3. Seul l'original confirmé a une origine certaine.

La fenêtre peut rester ouverte pendant l'extraction. Elle ne montre que les CD que ce programme a enregistrés ou importés, car il les reconnaît à leur `cd-info.json`.

Tout se trouve dans une base de données SQLite, `sammlung.db`, à côté des réglages. Tu choisis un autre dossier dans le programme d'installation ou dans Réglages, Sortie ; une base existante est alors déplacée aussi. Prends un disque de ce PC, pas un lecteur réseau : si la connexion est interrompue, la base peut être endommagée. Tu peux l'ouvrir avec un programme comme DB Browser for SQLite, mais ne la modifie pas : ce sont les fichiers `cd-info.json` des dossiers d'albums qui font foi. Si tu supprimes la base, le programme la reconstruit au prochain démarrage.

Si le dossier de la collection est inaccessible, par exemple parce que le NAS est éteint, la collection montre le dernier état connu.

**Exporter la liste** enregistre toute la collection ou le résultat de la recherche en PDF à imprimer et à envoyer, ou en tableau (CSV) pour Excel. Tu choisis si seuls les albums ou aussi tous les titres y figurent, et si la qualité est indiquée. Les dossiers n'y sont que si tu coches la case : ils révèlent où se trouve ta musique, alors laisse-les de côté si tu transmets la liste.

**Chercher une pochette :** si la pochette manque, **Chercher une pochette** et **Choisir une image du PC** apparaissent à côté de l'album choisi. La recherche montre des pochettes trouvées sur Internet pour l'artiste et l'album, aussi de différentes éditions. Si elle ne trouve rien, raccourcis le titre. L'image choisie va dans le dossier et dans les fichiers de musique, tout le reste ne change pas. Si aucune ne convient, **Chercher des images sur Google** ouvre ton navigateur avec l'artiste et l'album. Fais-y un clic droit sur l'image, choisis « Copier l'image » et clique dans le programme sur **Coller une image** ou appuie sur Ctrl+V. Tu peux aussi glisser dans la fenêtre l'image du navigateur ou un fichier image. Les images trouvées sur le web peuvent être protégées par le droit d'auteur.

**Unifier les noms :** si un artiste, un album ou un titre apparaît dans la collection sous différentes orthographes, comme « AC-DC » et « ACDC », le bouton **Orthographes** au-dessus de la liste indique le nombre de propositions. Tu y vois les orthographes avec la pochette et le nombre d'albums. Un clic fixe la bonne, ou tu en saisis une autre, par exemple « AC/DC ». En cas de doute, c'est la pochette qui compte. **Vérifier sur Internet** interroge MusicBrainz et Wikidata. Le programme unifie ensuite tous les albums en arrière-plan, et l'orthographe vaut aussi pour les nouveaux CD et la musique importée. Sous **Fixées**, tu la modifies ou la supprimes et tu annules les modifications. La fréquence de recherche de nouvelles différences se règle sous Réglages, Données, à **Vérifier les orthographes**, y compris « Jamais ». De lui-même, le programme ne change que ce que tu as fixé. Les fichiers et dossiers gardent leur nom, sauf si tu coches **Renommer fichiers et dossiers selon le modèle**. Les fautes de frappe comme « Alanis Morrisette » et le compositeur sont aussi vérifiés. Dans la fenêtre principale et lors de la modification, le programme demande déjà sous le champ de l'artiste, par exemple : Voulais-tu dire « Alanis Morissette » ? Pour cela, il envoie le nom à MusicBrainz, si ce service est activé. Rien ne change sans ton clic. Si tu changes l'artiste de l'album, les titres portant le même nom suivent.

**Compilations :** selon la source, les albums de plusieurs artistes portent « Various », « VA », « Diverse » ou semblable. À l’extraction, à la reprise et à la modification, le programme en fait toujours « Various Artists », dans les tags, dans le nom du dossier et dans la collection. Les artistes de chaque titre restent. Dans les réglages, onglet des données des titres, tu peux désactiver **Un seul nom pour les compilations** ou saisir un autre nom. Le programme ne modifie pas de lui-même les albums déjà dans la collection, il les propose sous **Orthographes**.

**Dossier :** le dossier où se trouvent les fichiers est indiqué avec l'album choisi. Un clic l'ouvre.

**Les albums de plusieurs CD** figurent dans la liste comme un seul album, les CD sont séparés à droite. Si les fichiers ne sont pas nommés selon le réglage, un bouton près de l'album les renomme, après un aperçu. Pour toute la collection, utilise **Harmoniser la numérotation** sous **Autres actions**. Le renommage se fait en arrière-plan, tu peux continuer à écouter de la musique et à lire des CD. Tu peux l'annuler : les albums terminés restent ainsi, les autres sont inchangés. Si le lecteur disparaît en cours de route, le programme rétablit l'album commencé au prochain démarrage. Les listes de lecture suivent.

**CD coupés en deux :** si les titres d'un CD forment deux albums dans la collection, par exemple 1 à 14 et 15 à 17, **Réunir** en refait un seul. Si les CD d'un album ont des titres légèrement différents, **Unifier les titres d’album** les uniformise.

**Grande pochette :** un clic sur la pochette l'affiche en grand, avec un lien pour chercher l'album sur internet. Pour les titres isolés, **Chercher une pochette** vaut pour une chanson.

**Compléter les pochettes :** la pochette est enregistrée dans chaque dossier d'album sous `cover.jpg` et `folder.jpg`, car les lecteurs cherchent des noms différents. Le bouton ajoute les fichiers manquants aux anciens albums et ne modifie pas ceux qui existent. Tu choisis les noms dans Réglages, Pochettes. Si une image téléchargée dépasse 600 Ko, le programme prend de lui-même la version plus petite.

**CD en double :** si tu insères un CD déjà entièrement enregistré, tu entends un son d'avertissement et le programme indique où il se trouve. Il n'est pas relu. Pour le relire quand même, règle « Fichier déjà présent » sur « Remplacer » dans les réglages.

## Comparer les doublons

**Comparer les doublons** dans la fenêtre **Collection** montre côte à côte les CD, albums et chansons présents plusieurs fois, avec le dossier, la taille, le format et la qualité. Quand la différence est nette, un conseil est indiqué. Rien n'est sélectionné : tu décides pour chaque version si elle reste, déménage ou est supprimée. Une version reste toujours dans la collection, et le programme vérifie d'abord qu'elle est bien là.

- **Déplacer :** la version va dans un dossier de ton choix en dehors de la collection.
- **Supprimer :** les fichiers vont dans la corbeille. Sur les clés USB, ils sont perdus définitivement. Sur les lecteurs réseau, ils peuvent être perdus définitivement, sauf si le NAS a sa propre corbeille.

**Versions :** si un album est présent plusieurs fois, **Comparer les versions** à côté ouvre seulement ses versions. **Suivre le conseil** garde la version conseillée et marque les autres à ranger : elles vont dans la corbeille, ou sont déplacées là où il n'y en a pas. Seul **Ranger** l'exécute, après une question. En dessous, les titres des versions sont côte à côte, tels qu'ils se trouvent vraiment dans les dossiers, avec durée et qualité. Les différences et les titres manquants sont en gras. Dans la liste de tous les doublons, **Comparer les titres** les affiche. Ce qui convient le mieux apparaît en vert clair avec une coche.

Une chanson présente sur un album et sur un best of ne compte pas comme doublon. Pour voir aussi ces chansons, coche **Montrer aussi les chansons présentes sur plusieurs albums, par exemple sur un best of**. Si tu en supprimes une, l'album n'est plus complet ; le programme le signale. Ce qui a été fait est noté sous `PhonoCrate-Protokolle`.

## Classique, musique de film et livres audio

Le programme classe les albums dans les domaines **Musique**, **Classique**, **Musique de film**, **Livres audio**, **Sons de la nature** et **Bruitages et effets**. Il se fie au genre, pour les CD aussi à MusicBrainz, et compte les fichiers M4B parmi les livres audio. Tout reste dans une seule collection, où tu peux afficher un domaine seul. Si le programme se trompe, change le **Domaine** dans la fenêtre principale ou sous **Modifier**, aussi pour plusieurs albums à la fois. Si tu choisis toi-même le domaine, le programme inscrit aussi le genre correspondant, par exemple « Livre audio ». Il vient en premier, les genres existants restent derrière, séparés par un point-virgule, et les valeurs vides de sens comme « misc » disparaissent. Si tu changes encore de domaine, il est retiré. Sous Réglages, **Domaines**, tu choisis pour chaque domaine quel genre est inscrit et s'il l'est. Si le programme reconnaît lui-même le domaine et que le genre de la source n'y correspond pas, le bon genre passe devant : pour une bande originale, « Classical » devient « Musique de film; Classical ».

**Genres en étiquettes :** dans la fenêtre principale et sous **Modifier**, chaque genre apparaît comme une étiquette. Écris-en un et appuie sur Entrée pour l'ajouter, le ✕ l'enlève, et en dessous se trouvent les genres les plus fréquents de ta collection à cliquer. Le premier est le genre principal, en couleur ; un clic sur un autre le place devant. Dans la collection, un clic sur un genre à côté de la pochette montre tous les albums de ce genre.

**Tes propres domaines :** sous Réglages, **Domaines**, tu crées les tiens, par exemple pour les chansons pour enfants. Tu peux renommer, ordonner et désactiver tous les domaines sauf Musique, et supprimer les tiens. Avec les **Mots-clés**, le programme classe tout seul : ils comptent dans le genre et comme mots entiers dans le titre de l'album. Un genre connu passe avant le titre, une bande originale de « Star Trek » reste donc de la musique de film. Ce que tu fixes à la main reste toujours. Si tu supprimes un domaine, le programme demande dans quel autre mettre ses albums. Les fichiers restent où ils sont.

**Dossiers à part :** par défaut, tous les domaines partagent les mêmes dossiers. Sous Réglages, **Domaines**, tu donnes à chaque domaine le sien, par exemple `Classique/{komponist}/{album}`. Il se trouve dans la collection. Cela vaut pour les nouveaux albums. Les autres déménagent quand tu les sélectionnes et les enregistres sous **Modifier** ; tu vois d'abord un aperçu.

**Les livres audio** s'importent comme l'ancienne musique. Les fichiers M4B restent inchangés et gardent leurs chapitres. S'il manque des numéros de titre, l'ordre des noms de fichiers compte. Les listes de lecture remplies par des règles ne contiennent des livres audio que si tu indiques leur genre. Le champ **Lu par** contient les narrateurs, séparés par des virgules. Il n'apparaît que pour les livres audio, dans la fenêtre principale, sous **Modifier** et dans la collection, et la recherche les trouve. L'artiste reste l'auteur. C'est enregistré dans un champ à part du fichier (`NARRATOR`) et, s'il est libre, dans le champ compositeur, car certains lecteurs de livres audio ne regardent que là. S'il manque le narrateur pour des albums de la collection, **Chercher les narrateurs** aide, près de l'album ou sous **Autres actions** pour tous. Choisis une proposition trouvée sur Internet ou lis le nom sur la grande pochette. Rien n'est enregistré avant l'aperçu.

## Modifier les tags et les pochettes

Sélectionne un album dans la **Collection**, ou plusieurs avec Ctrl et Maj, et clique sur **Modifier**. Cela marche aussi avec des titres isolés si tu passes en haut à **Titres seuls**.

**Reconnaître au son :** si les titres manquent ou sont faux, clique sur **Reconnaître au son** dans la fenêtre **Modifier**. Le programme écoute les deux premières minutes de chaque titre et interroge le service AcoustID. Tu vois toutes les propositions, les plus sûres sont déjà cochées, et tu choisis ce qui est repris. Si plusieurs titres figurent ensemble sur un album, il propose aussi l’album. Comme toujours, rien n’est enregistré avant l’aperçu. AcoustID exige de chaque utilisateur une clé personnelle gratuite, le programme la demande la première fois. Le service ne connaît généralement pas la musique que tu as enregistrée toi-même.

**Annuler la modification :** Après une modification, le bouton **Annuler la modification** apparaît en bas. Il rétablit les tags, noms de fichiers, dossiers et pochettes de tous les albums concernés, même s’ils sont nombreux. Cela vaut pour la dernière modification et tant que le programme est ouvert.

**Sans passer par la collection :** fais glisser un dossier d’album ou ses fichiers depuis l’Explorateur sur la fenêtre principale ou la collection. Cela marche aussi avec les albums encore dans le dossier des CD copiés. Le dossier doit contenir le fichier `cd-info.json`. S’il se trouve ailleurs, par exemple sur une clé, seuls les tags et les noms de fichiers changent, le dossier garde son nom.

- **Champs communs :** artiste, album, année et genre valent pour tous les albums sélectionnés. Là où ils diffèrent, le champ affiche « ‹conserver› » et chaque album garde sa valeur. « ‹vider› » supprime l'année ou le genre. La liste déroulante contient les valeurs déjà utilisées.
- **Titres :** dans la liste, tu modifies les numéros, les titres et les artistes un par un. **Remplir** attribue un artiste à tous les titres de la liste. Si tu changes l'artiste de l'album, les titres du même artiste suivent, les invités restent.
- **Réunir plusieurs CD :** sélectionne-les, donne-leur à tous le même nom d'album et coche **Numéroter les CD dans cet ordre**. C'est l'ordre de la liste qui compte.
- **Pochette :** une image choisie remplace la pochette de tous les albums sélectionnés. Pour un seul album, le programme peut chercher sur Internet.
- **Renommer :** les fichiers et les dossiers sont nommés selon ton modèle. Sans la coche, seuls les tags changent. Si tu as deux fois le même CD, le second reçoit son propre dossier, terminé par « (2) ».

**Aperçu** montre chaque modification avec l'ancienne et la nouvelle valeur, et les anciens et nouveaux noms de fichiers. Seul **Enregistrer** les écrit. Un tableau des modifications se trouve ensuite dans la collection, sous `PhonoCrate-Protokolle`.

L'album, l'année, le genre, le compositeur, le domaine et la pochette valent toujours pour un album entier, pas pour des titres isolés. Le programme laisse les autres tags inchangés, par exemple le commentaire. Pour cela, il y a Mp3tag.

## Écouter de la musique

Dans la **Collection**, sélectionne des albums ou des titres et clique sur **Lire**. Un double clic marche aussi. Un double clic sur un titre lit l'album à partir de là, et le titre en cours est marqué. La barre du bas montre ce qui est en cours, avec pause, suivant, aléatoire, répétition et volume.

- **File d’attente :** le bouton avec les lignes dans la barre l'ouvre. Glisses-y des albums ou des titres avec la souris et change leur ordre, ou utilise les boutons et la touche Alt avec les flèches.
- **Fondu enchaîné :** règle jusqu'à 12 secondes dans la file d'attente. Désactivé, les titres se suivent sans pause, ce qui convient aux albums live et au classique.
- **Affichage de la musique :** au-dessus de la barre dans la collection, avec deux aiguilles comme sur une platine cassette, des barres selon la hauteur des sons ou la forme d'onde. Vert : normal, orange : fort, rouge : proche de la limite. Un clic sur le titre le replie.
- **Égaliseur :** lui aussi au-dessus de la barre, replié et désactivé au début. Dix curseurs de 31 Hz à 16 kHz, des modèles comme **Renforcer les graves** ou **Classique**, et les tiens. Un double-clic remet un curseur à zéro. Avec **Selon le domaine**, le modèle change tout seul, par exemple pour les livres audio. Il ne change que ce que tu entends, jamais les fichiers, et baisse le volume pour que rien ne sature. Dans l’égaliseur, tu choisis 5, 10, 15 ou 31 bandes et tu peux saisir les tiennes sous **Fréquences**.
- **Sur le côté plutôt qu'en bas :** sous Réglages, **Affichage**, tu places l'affichage et l'égaliseur à gauche ou à droite, chacun séparément. Si la fenêtre est trop étroite, ils restent en bas.
- **Faire de la place :** Un clic sur l’intitulé replie les interprètes, les albums, la pochette ou les titres en une bande étroite, le clic suivant les rétablit. **Compact** ne laisse que les albums et les titres, **Tout afficher** rétablit tout.
- **Voir moins :** Dans les réglages, sous **Affichage**, décoche tout ce dont tu n’as pas besoin dans les fenêtres, ou clique sur **L’essentiel seulement**. Les fonctions restent, seul l’affichage disparaît. Les avertissements et les erreurs restent toujours visibles.
- **Ce qui vient ensuite :** dans la collection et dans la file d'attente, le titre en cours est vert et porte un ▶. Le suivant est jaune clair (+1), celui d'après jaune plus foncé (+2), le troisième orange clair (+3). L'Auto-DJ choisit lui aussi les trois suivants à l'avance dès qu'il connaît leur tempo. Si tu déplaces un titre, l'ordre change aussitôt.
- **Auto-DJ :** le bouton avec le casque dans la barre l'active. Il choisit dans la file d'attente le titre dont le tempo convient le mieux, ajuste le tempo jusqu'à 8 % sans changer la hauteur du son et mixe les deux en rythme. Ensuite, le titre retrouve son propre tempo. Ce que tu déplaces toi-même reste à sa place. Si aucun tempo ne convient ou si le rythme n'est pas net, il fait un simple fondu enchaîné. La première fois, il détermine le tempo en arrière-plan, quelques secondes par titre. Il ne modifie pas tes fichiers de musique, seulement l'ordre de la file d'attente.
- **Deux platines :** le bouton avec les deux disques dans la barre les ouvre, pour mixer toi-même. Fais glisser des titres de la collection ou de la file d'attente sur la platine A et la platine B. Au premier chargement, le programme détermine le tempo, la mesure et la forme d'onde. En haut, les deux formes d'onde défilent l'une au-dessus de l'autre : le bleu est la basse, le gris le reste, les lignes entières marquent le début de chaque mesure, les traits courts les autres temps. **Synchro** reprend le tempo et la mesure de l'autre platine, la hauteur du son ne change pas. À la main, tu modifies le tempo de 16 % au plus, un double-clic sur le curseur le rétablit. Le curseur de fondu passe d'une platine à l'autre, **Passer à l’autre** le fait en 8 secondes. Les platines et le lecteur normal ne jouent jamais en même temps. Si tu fermes la fenêtre, la musique s'arrête. Il n'y a pas de préécoute au casque.
- **Sans mode DJ :** si tu ne veux voir ni Auto-DJ ni platines, décoche **Afficher le mode DJ** dans les réglages, sous **Affichage**.
- **Même volume pour tous les titres :** le programme mesure chaque titre à la première écoute et garde le résultat à côté des réglages. Il ne modifie pas les fichiers de musique. Un album lu dans l'ordre garde ses passages doux et forts.
- **Formats :** le programme lit lui-même FLAC, MP3, OGG, Opus, WAV et AIFF. Pour M4A, M4B, WMA et d'autres, il lui faut ffmpeg.

Si le lecteur réseau disparaît un instant, le titre en cours continue le plus souvent, car il est déjà en mémoire.

## Listes de lecture

Dans la fenêtre **Collection**, **Listes de lecture** ouvre tes listes. Il y en a deux sortes :

- **À la main :** sélectionne des albums ou des titres et clique sur **Ajouter à une liste**. Change l'ordre avec **Monter** et **Descendre**.
- **Remplir selon des règles :** indique un genre, des années ou des mots, par exemple rock de 1980 à 1989. La liste contient alors tous les titres correspondants et ajoute les nouveaux d'elle-même.

Chaque liste est un fichier M3U8 dans le dossier `Playlists` de la collection. VLC et d'autres lecteurs l'ouvrent. **Lire** la joue dans PhonoCrate et **Ouvrir dans un autre lecteur** l'ouvre dans le programme par défaut de Windows. Si tu renommes des titres ou les remplaces par une meilleure version, le programme met les listes à jour.

**Transférer vers le lecteur** emporte les listes et les enregistre sur le lecteur en `.m3u`, car Bluesound ne mentionne que cette extension. Relance ensuite l'indexation du lecteur. Cela n'a pas encore été essayé sur un Bluesound Vault.

## Extraire vers A, collectionner dans B

Dans Réglages, Sortie, il y a deux dossiers : **Enregistrer les CD dans** et **Dossier de la collection**. Si le second est vide, c'est le même dossier. Tu peux ainsi extraire rapidement vers le disque local et garder la collection sur le NAS.

Si les dossiers sont différents, un bouton pour **ajouter les CD extraits** apparaît dans la fenêtre **Collection** dès que quelque chose attend. Il montre un aperçu et copie les CD dans la collection avec vérification, sommes de contrôle et journal. Les fichiers locaux restent jusqu'à ce que tu les supprimes. Le programme signale dans les deux cas les CD que tu as déjà. Aucun des deux dossiers ne doit se trouver dans l'autre.

« Sauvegarder la collection » et « Transférer vers le lecteur » partent toujours de la collection.

## Sauvegarder des DVD

L'onglet **DVD** transforme les films en DVD en fichiers MP4 et les DVD de données en fichiers ISO. À l'insertion d'un DVD, le programme passe sur cet onglet et démarre si « Les nouveaux DVD sont sauvegardés aussitôt » est activé. Le dossier cible, les formats et la qualité s'y trouvent sous **Réglages**.

- Le programme détecte les DVD protégés contre la copie et les signale. Il ne les sauvegarde pas, même en ISO ou en dossier, car il devrait contourner la protection.
- Avant la sauvegarde, tu choisis avec les cases quels titres deviennent des MP4 ou MKV, et tu peux leur donner tes propres noms de fichier. Les titres courts sont d’abord décochés. L’ISO et le dossier contiennent toujours tout le DVD. La sauvegarde automatique suit le choix par défaut.
- **Lire le DVD** relance le DVD inséré, **Éjecter** ouvre le tiroir.
- Si le lecteur ne répond pas pendant la lecture, tu peux à tout moment **Annuler** ou **Éjecter**. Si rien ne vient du disque pendant 60 secondes, le programme s’arrête tout seul et donne la raison. Cette durée se règle dans les réglages des DVD, dans la partie avancée.
- Si le dossier existe déjà ou si le DVD est déjà sauvegardé, c'est le réglage qui décide. Avec **Demander**, le programme attend ta réponse. Les réglages DVD s'ouvrent aussi par la roue dentée.
- Pendant la lecture d'un CD ou en mode série, la détection des DVD est en pause. À l'inverse, les CD sont en pause pendant la sauvegarde d'un DVD.
- Le MP4 offre deux options, toutes deux désactivables dans les réglages des DVD. **Mouvement fluide** donne aux concerts et aux enregistrements télévisés 50 images par seconde au lieu de 25, les films de cinéma restent tels quels. **Conserver aussi le son original** ajoute à côté de la piste stéréo le son du DVD sans perte, y compris en surround. Tu choisis cette seconde piste dans le lecteur.
- Le MP4 nécessite ffmpeg, voir plus bas.

## Mises à jour

Dans Réglages, **Mises à jour**, tu vois s'il existe une nouvelle version et ce qui change. Le bouton de mise à jour la télécharge depuis GitHub, vérifie la somme de contrôle et remplace `PhonoCrate.exe`. Les réglages et la collection restent. Le programme vérifie au démarrage, puis toutes les six heures. Tant qu'une nouvelle version est disponible, la roue dentée et l'onglet **Mises à jour** sont en couleur. Il n'installe rien de lui-même. Le programme ne tourne qu'une seule fois : un second démarrage ramène la fenêtre ouverte au premier plan. Après une mise à jour, **Redémarrer maintenant** apparaît en haut de la fenêtre principale. Si quelque chose est encore en cours, le programme attend la fin.

Si une nouvelle version ne démarre pas, la précédente se trouve à côté, sous le nom `PhonoCrate.alt.exe`.

## Anciennement « CD-Ripper »

Jusqu'à la version 0.12.0, le programme s'appelait CD-Ripper. Si le fichier du programme s'appelle encore `CD-Ripper.exe`, il devient `PhonoCrate.exe` au prochain démarrage. Le démarrage automatique et les raccourcis du bureau, du menu Démarrer et de la barre des tâches sont adaptés. Recrée les raccourcis placés ailleurs.

À partir de la version 0.15.0, les dossiers s'appellent aussi PhonoCrate. Au premier démarrage, `%APPDATA%\CdRipper` et `%LOCALAPPDATA%\CdRipper` sont renommés, les réglages suivent. Un dossier `CD-Ripper` dans ton dossier de musique reste et continue de servir. Si l'un d'eux est en cours d'utilisation, il reste et le prochain démarrage réessaie. Dans la collection, `CD-Ripper-Protokolle` devient `PhonoCrate-Protokolle`. Les sauvegardes gardent leur fichier `cd-ripper-sicherung.json`. Tous les autres dossiers que tu as choisis restent tels quels.

## ffmpeg

Le programme gratuit ffmpeg convertit les anciens formats de musique et les films en DVD. Il n'est pas nécessaire pour extraire des CD. Il ne fait pas partie du paquet :

- Si un ffmpeg adapté se trouve déjà sur le PC, le programme le trouve et l'utilise. Il cherche à côté de `PhonoCrate.exe`, dans le chemin de recherche de Windows, chez winget, Chocolatey et Scoop et dans les dossiers de programmes. Les versions réduites sans les formats nécessaires sont ignorées.
- Sinon, un clic le télécharge (39 Mo, un peu plus de 100 Mo après extraction) : là où il manque, ou dans Réglages, **Mises à jour**. La source est le paquet [imageio-ffmpeg](https://pypi.org/project/imageio-ffmpeg/) avec la version Windows de [gyan.dev](https://www.gyan.dev/ffmpeg/builds/). La somme de contrôle et le démarrage sont vérifiés avant qu'il ne remplace une version plus ancienne. Il se trouve ensuite dans `%LOCALAPPDATA%\PhonoCrate\ffmpeg`.
- Sous **Mises à jour**, tu vois sa version, son emplacement et s'il existe une version plus récente du ffmpeg téléchargé. Le programme ne modifie pas un ffmpeg installé ailleurs.

## Importer l'ancienne musique

Reprend dans ta collection la musique de dossiers plus anciens, par exemple d'un Bluesound Vault ou d'un disque de sauvegarde.

1. Ouvre la **Collection** et clique sur **Autres actions**, **Importer l'ancienne musique**.
2. Indique comme cible le dossier de la nouvelle collection, par exemple `\\NAS\Musique\Collection`. Il ne doit pas être le même qu'un ancien dossier. Le programme le retient.
3. Ajoute un ou plusieurs anciens dossiers, y compris des chemins réseau, et clique sur **Créer l'aperçu**. Cette étape ne fait que lire.
4. Parcours l'aperçu. La coche décide de ce qui est repris. Passe la souris sur un album pour voir les anciens et les nouveaux noms de fichiers.
5. Clique sur **Copier**.

Ce que signifie l'aperçu :

- **Prêt :** toutes les informations sont là. L'album est copié, renommé et tagué. S'il manque quelque chose, le programme cherche sur Internet. Les informations existantes restent.
- **En double :** l'album est déjà dans la collection, ou en meilleure version dans l'un des anciens dossiers. FLAC passe avant MP3, complet avant incomplet. Il n'est ni copié ni supprimé. Si MP3 est activé dans les réglages, les versions MP3 existantes sont reprises en plus de FLAC.
- **Meilleure version :** l'album existe déjà, mais il sonne mieux ici. L'aperçu montre la qualité des deux versions et une recommandation, et la case est cochée. La copie ne remplace que les titres de meilleure qualité ; les tags, les noms de fichier et la pochette de la collection restent. Les anciens fichiers vont dans le dossier `PhonoCrate-Ersetzt` de la collection, classés par date. Tu peux le vider à la main.
- **À préciser :** l'artiste, l'album ou les titres manquent et n'ont pas été trouvés. Si tu coches quand même, l'album est repris et apparaît dans la liste **À compléter**.

Le bouton **CD extraits** ajoute le dossier dans lequel le programme extrait. Si tu changes le dossier de la collection, indique ici l'ancien. Les sommes de contrôle et les journaux de tes CD extraits suivent alors.

Les anciens dossiers restent tels quels tant que tu n'actives pas **Supprimer la source après la copie**. Chaque copie est relue et comparée à l'original. Le journal de ce qui est allé où se trouve dans la collection, sous `PhonoCrate-Protokolle`. Si tu annules, les albums terminés restent, et un nouveau passage continue avec le reste.

**Supprimer la source après la copie** fait le ménage dans les anciens dossiers après la copie. La case est toujours décochée au départ. Le programme compare encore une fois la musique de chaque fichier avec la copie par somme de contrôle, indique le nombre, la taille et les dossiers, puis demande confirmation. Les fichiers convertis et tout ce qui ne peut pas être comparé avec certitude restent. Il ne supprime jamais rien sur les lecteurs réseau. Sur les disques durs, les fichiers vont dans la corbeille ; sur les clés USB, ils sont perdus définitivement.

**Chansons isolées :** les fichiers comme `Ace of Base - Cool Summer.mp3` qui n'appartiennent pas à un album complet vont dans `Ace of Base/Titres seuls`. Si les tags manquent, le programme prend l'artiste et le titre dans le nom du fichier. Si les tags indiquent un album, il cherche le bon numéro de titre sur MusicBrainz et place la chanson dans le dossier de l'album. Si la même chanson est déjà dans la collection, elle compte comme doublon. Seules les chansons dont l'artiste ou le titre ne peut pas être déterminé restent à préciser.

**Formats :**

| Ancien fichier | Dans la collection |
|---|---|
| FLAC, MP3 | inchangé |
| WAV, AIFF, ALAC, APE, WavPack, WMA Lossless | FLAC, vérifié bit par bit |
| DSF (DSD) | FLAC en 88,2 kHz et 24 bits |
| M4A, OGG, WMA | inchangé, ou MP3 si tu le souhaites |
| M4B (livre audio) | inchangé, avec les chapitres |
| AAC | M4A sans réencodage, ou MP3 si tu le souhaites |
| Opus, Musepack | MP3 |

Garder M4A, OGG et WMA donne un meilleur son, car chaque nouvelle conversion coûte de la qualité. C'est le programme gratuit ffmpeg qui convertit. S'il manque, un bouton de téléchargement apparaît. Le K-Lite Codec Pack ne remplace pas ffmpeg : il est prévu pour la lecture. Les deux fonctionnent côte à côte. Les fichiers protégés (M4P) et les formats rares comme DFF sont seulement comptés dans l'aperçu.

Pour les copies FLAC complètes, le programme reconnaît le CD à la durée des titres. Si tu l'insères plus tard, il sait que tu l'as déjà. **Vérifier la copie** fonctionne aussi avec ces albums.

## Sauvegarder la collection

Tient à jour une copie de toute la collection sur un autre disque. Tu la trouves dans la fenêtre **Collection**.

1. Choisis un dossier sur l'autre disque. S'il contient déjà autre chose, le programme propose le sous-dossier `Musik-Sicherung`, pour que rien ne se mélange.
2. Le programme compare et montre ce qui est nouveau, modifié ou disparu.
3. **Sauvegarder** ne transfère que ces fichiers et relit chaque copie pour la vérifier.

Rien n'est supprimé : les fichiers remplacés ou disparus vont dans le dossier `Alte Fassungen` de la sauvegarde, classés par date. Tu peux le vider à la main si la place manque. Si tu ne fais que renommer des fichiers, le programme renomme aussi les copies au lieu de les transférer à nouveau.

Une sauvegarde annulée reprend au même endroit la fois suivante. Si la collection est inaccessible ou vide, il ne se passe rien. S'il manque un nombre frappant de fichiers, le programme avertit avant de sauvegarder.

**Sauvegarde automatique :** une fois que tu as fait une première sauvegarde à la main, le programme s'en charge seul, chaque semaine par défaut. Dans Réglages, **Sauvegarde**, tu choisis chaque jour, chaque semaine, chaque mois, à chaque branchement du disque ou jamais, ainsi que l'heure au plus tôt.

- Si le disque n'est pas là au moment prévu, la sauvegarde se fait dès que tu le branches. S'il reste absent longtemps, le programme le rappelle.
- Le programme doit être ouvert. Si tu le souhaites, il démarre réduit avec Windows.
- La progression et le résultat s'affichent en haut de la fenêtre principale. Ne débranche pas le disque avant la fin de la sauvegarde.
- S'il manque un nombre frappant de fichiers dans la collection, il s'arrête et te demande, au lieu de les écarter aussi dans la sauvegarde.
- Aucune sauvegarde ne démarre pendant la lecture d'un CD.

**Vérifier la sauvegarde** lit toute la sauvegarde et la compare aux sommes de contrôle de `phonocrate-sicherung.json`. Les dommages du disque deviennent ainsi visibles. Cela vaut la peine après la première sauvegarde, puis une ou deux fois par an.

## Transférer vers un lecteur

Met à jour un lecteur doté de sa propre mémoire, par exemple le Bluesound Vault, d'après la collection. Tu trouves cette fonction dans la fenêtre **Collection**.

- Seules la musique et les pochettes sont transférées. Si un titre existe en FLAC et en MP3, seul le FLAC est repris, sinon chaque album apparaîtrait deux fois dans la bibliothèque.
- La fois suivante, seuls les fichiers nouveaux et modifiés sont transférés. Ce que tu retires de la collection disparaît aussi du lecteur. Cela ne concerne que les fichiers que le programme y a mis lui-même. Il ne touche jamais aux autres.
- Le programme ne garde pas d'anciennes versions sur le lecteur. La sauvegarde est là pour ça.

**Comment mettre le Vault à jour :**

1. Reprends la musique du Vault dans la collection avec **Importer l'ancienne musique**.
2. Crée de nouveau l'aperçu pour le Vault. Si tous les albums indiquent maintenant « en double » et qu'aucun fichier n'est signalé comme illisible ou non pris en charge, tout a été repris.
3. Sauvegarde la collection et lance **Vérifier la sauvegarde**.
4. Pour essayer, transfère dans un sous-dossier vide du Vault et écoute le résultat.
5. Seulement ensuite, vide le dossier de musique du Vault dans l'Explorateur Windows. Le programme ne le fait volontairement pas lui-même.
6. **Transférer vers le lecteur**, puis lance « Reindex music collection » dans l'application BluOS.

Tu trouves le Vault dans l'Explorateur sous « Réseau » ou par son adresse IP, par exemple `\\192.168.1.50`. Si Windows demande une identification, connecte-toi en tant qu'invité (Guest). Selon le fabricant, la musique se trouve dans le dossier `Shared` ou `Music`.

## Créer des MP3 à partir de FLAC

Sélectionne des albums ou des titres dans la collection et clique en bas sur **Créer des MP3**. Les fichiers MP3 sont placés avec tags et pochette à côté des fichiers FLAC, qui restent inchangés. La qualité se règle sous **Réglages**, **Sortie**. Ce qui existe déjà en MP3 est ignoré. Les FLAC d’une résolution supérieure à celle d’un CD nécessitent ffmpeg.

## Musique pour clé, carte mémoire, lecteur MP3 ou téléphone

**Vers clé ou téléphone** copie la musique sélectionnée, le résultat de la recherche, une liste de lecture ou toute la collection.

- **Format :** En MP3, tous les appareils la lisent. Les MP3 existants sont copiés, tout le reste est converti. Sinon, les fichiers sont copiés tels quels.
- **La fois suivante**, le programme ne copie que ce qui est nouveau ou modifié. Il n’efface rien sur la destination et laisse tranquilles les fichiers qui ne viennent pas de lui. Il y note ce qu’il a copié dans `phonocrate-export.json`.
- **Android :** Si Windows n’affiche pas de lettre de lecteur pour le téléphone, choisis un dossier sur le PC, puis fais-le glisser dans l’Explorateur vers le dossier « Music » du téléphone.
- **iPhone et iPod touch :** Le plus simple est l'application gratuite [VLC](https://apps.apple.com/app/vlc-media-player/id650377962). Copie ici la musique dans un dossier du PC, active dans VLC, sous Réseau, le partage par Wi-Fi, ouvre l'adresse affichée dans le navigateur du PC et glisse les fichiers sur la page. Les deux appareils doivent être sur le même Wi-Fi et VLC doit rester ouvert. La musique se trouve ensuite dans VLC, pas dans l'application de musique d'Apple. Les étapes figurent aussi dans la fenêtre, sous **iPhone et iPod touch : comment faire**. Pour l'application de musique d'Apple, ajoute le dossier dans le programme d'Apple sur le PC ; iTunes ne connaît pas le FLAC.

Éjecte la clé ou la carte dans Windows avant de la retirer. **Transférer vers le lecteur** est autre chose : cela garde un appareil comme le Bluesound Vault à jour avec toute la collection.

## Écouter dans le navigateur

**Écouter dans le navigateur** dans la collection affiche tes albums sur téléphone, tablette ou iPod, avec pochettes, recherche et lecteur. Aucune application n’est nécessaire. C’est désactivé au départ.

- Active-le dans la fenêtre et scanne le code QR avec l’application appareil photo. Chaque code sert pour un seul appareil. Enregistre ensuite la page comme favori.
- Le PC doit être allumé avec PhonoCrate ouvert, et les deux doivent être sur le même réseau. Tu peux retirer les appareils connectés à tout moment. Ils ne peuvent rien modifier ni supprimer.
- Ce que le navigateur ne sait pas lire est converti en MP3 pendant la lecture, le premier morceau commence alors un peu plus tard. Pour les formats autres que FLAC et MP3, il faut ffmpeg.

## Retaguer plus tard

Chaque dossier d'album contient `cd-info.json` avec l'identifiant de disque MusicBrainz, l'identifiant FreeDB, la table des matières du CD et les sommes de contrôle. L'identifiant de disque figure aussi dans les tags.

Avec **Retaguer**, tu choisis un dossier d'album. Le programme cherche de nouveau, aussi d'après un artiste ou un album modifié. **Écrire les tags** met ensuite à jour les tags, les noms de fichiers, le dossier et la pochette. Tu n'as pas besoin du CD. Mp3tag peut aussi modifier les fichiers. Si tu les renommes là-bas, Retaguer ne les trouve plus.

## Réglages

Tout se règle dans la fenêtre **Réglages**. Les réglages sont enregistrés dans `%APPDATA%\PhonoCrate\einstellungen.json`. S'il y a un `einstellungen.json` à côté de l'EXE, c'est celui-ci qui compte. Un clic sur le point d'interrogation à côté d'un réglage l'explique brièvement.

**Dans l'Explorateur :** un clic droit sur un dossier ou des fichiers musicaux montre le menu **PhonoCrate** avec **Lire**, **Modifier**, **Ajouter à la collection** et **Créer des MP3**. Sous Windows 11, il se trouve dans « Afficher d'autres options ». Il se désactive dans les réglages et disparaît à la désinstallation.

Paramètres pour les dossiers et les noms de fichiers :

| Paramètre | Signification |
|---|---|
| `{cdnr}` | Numéro de titre complet : 01, 02, ou 101, 201 s'il y a plusieurs CD |
| `{nr}` | Numéro de titre sans numéro de CD |
| `{titel}`, `{kuenstler}` | Titre et artiste du morceau |
| `{albumkuenstler}`, `{album}` | Artiste et nom de l'album |
| `{jahr}`, `{genre}` | Année, genre |
| `{komponist}` | Compositeur, sinon artiste de l'album |
| `{sprecher}` | Narrateur d'un livre audio, sinon vide |
| `{cd}`, `{cds}` | Numéro du CD, nombre de CD |
| `{cdordner}` | « CD 1 » s'il y a plusieurs CD, sinon vide |
| `{format}` | FLAC ou MP3 |

Une barre oblique sépare les dossiers. Pour un dossier par format, utilise par exemple `{format}/{albumkuenstler}/{album} ({jahr})`.

Sous **Noms de fichiers**, **Albums de plusieurs CD**, tu choisis si tous les CD partagent un dossier ou si chacun a le sien. Dans un seul dossier, `{cdnr}` place le numéro du CD devant : 101, 102, 201, 202. Avec des dossiers « CD 1 » et « CD 2 », chaque CD commence à 01. Quand tu changes, le programme demande s'il doit adapter les albums existants. Les albums d'un seul CD gardent 01, 02. `{nr}` est déjà compris dans `{cdnr}`. Avec le sélecteur **Numérotation** en haut de la fenêtre principale, tu choisis 01 ou 101 à la main, même avant d'insérer le CD. Il vaut jusqu'à ce que tu le changes ou que tu fermes le programme.

Les DVD bonus ne sont pas comptés. Si le numéro du CD manque dans les données, saisis-le dans la fenêtre principale, à « CD … sur … ».

## D'où viennent les données

- MusicBrainz pour les titres, Cover Art Archive pour les pochettes : activés, gratuits, sans compte. Wikidata uniquement quand tu vérifies une orthographe.
- GnuDB, le successeur de freedb : interrogé quand MusicBrainz n'est pas sûr. Le service exige une adresse e-mail. Saisis-la dans Réglages, Données, sinon il est ignoré.
- Discogs: This application uses Discogs' API but is not affiliated with, sponsored or endorsed by Discogs.
- Bibliothèque nationale allemande (Deutsche Nationalbibliothek) : uniquement quand tu cherches les narrateurs de livres audio, sans compte. L'auteur et le titre sont transmis.
- AcoustID : seulement si tu cliques sur « Reconnaître au son », avec ta propre clé gratuite.
- Base de données CUETools pour comparer les sommes de contrôle : activée, sans compte. Seule la table des matières du CD est transmise.

Le dossier `Datenschutz` explique quelles données sont transmises (`fr.md`).

## La copie est-elle sans erreur ?

Après la lecture, le programme compare chaque titre aux sommes de contrôle d'autres personnes :

- **Confirmé (n copies) :** d'autres ont lu exactement les mêmes données. La copie est sans erreur.
- **Enregistré, mais incertain :** le reste du CD correspond à d'autres copies, pas ce titre. Nettoie le CD et insère-le de nouveau, seul ce titre sera relu. Hors du mode série, il n'est pas éjecté de lui-même.
- **Non confirmé :** la base de données ne connaît pas ce pressage. Cela n'indique pas une erreur.

Les sommes de contrôle de ta copie se trouvent dans `cd-info.json` et dans le journal. Pour vérifier sans CD des albums déjà enregistrés : **Retaguer**, choisis le dossier de l'album, **Vérifier la copie**. Cela ne marche qu'avec des fichiers FLAC. Si un titre diffère, l'album va dans la liste **À compléter**. Le programme relit aussi chaque fichier FLAC terminé et le compare à ce qui vient du CD. Pendant la lecture, le PC ne se met pas en veille tout seul.

AccurateRip n'est pas intégré, car il exige une autorisation de ses exploitants.

## Clavier, lecteurs d'écran et grands caractères

- Tout fonctionne sans souris. La touche Tab passe d'un champ à l'autre, les flèches servent dans les listes et les onglets, la barre d'espace active les boutons et coche les cases.
- Les champs, les listes et les barres de progression ont un nom pour les lecteurs d'écran comme le Narrateur de Windows ou NVDA. Les messages sont lus dès qu'ils apparaissent.
- PhonoCrate suit les thèmes de contraste de Windows et la taille du texte réglée dans Windows sous « Accessibilité ». Une nouvelle taille s'applique après un redémarrage du programme.

Personne n'a encore essayé avec un lecteur d'écran. Si tu en utilises un, ton avis sur GitHub nous intéresse.

## Si quelque chose ne marche pas

Tu peux sélectionner les textes à la souris et les copier avec Ctrl+C. Dans les listes, sur les boutons et les étiquettes, utilise le clic droit. **Copier les infos** dans la fenêtre principale met tout ce qui concerne le CD inséré dans le presse-papiers.

- La fenêtre reste vide ou le programme ne démarre pas : envoie `start.log`, `fehler.log` et, s'il existe, `haenger.dmp` depuis `%APPDATA%\PhonoCrate`. Ces fichiers restent sur ton PC tant que tu ne les envoies pas.
- Un CD n'est pas reconnu : clique sur **Lire le CD** et vérifie le champ « Lecteur » dans Réglages, Lecteur.
- Deux lecteurs se gênent ou sont lents : **Tester les lecteurs** dans les réglages, onglet du lecteur, lit d’abord séparément, puis en même temps, et te dit ce qui vaut la peine chez toi. Rien n’est enregistré. Tu peux copier le rapport.

## Compiler soi-même

Le code source se trouve sur [GitHub](https://github.com/spoa-app/phonocrate). Avec le SDK .NET 10 :

    dotnet test tests/PhonoCrate.Tests
    dotnet test tests/PhonoCrate.App.Tests
    dotnet publish src/PhonoCrate.App -c Release -r win-x64 -o ausgabe

Les tests ont besoin de ffmpeg.

Bibliothèques utilisées : Avalonia (MIT), Microsoft.Data.Sqlite (MIT), SQLite (domaine public), TagLibSharp (LGPL 2.1), libsndfile (LGPL 2.1, contient entre autres LAME, mpg123 et FLAC).

## Licence

Copyright © 2026 SPoA.app. Sous licence EUPL, version 1.2 (`LICENSE.txt`, [versions dans toutes les langues de l'UE](https://interoperable-europe.ec.europa.eu/collection/eupl/eupl-text-eupl-12)). Les licences des composants utilisés se trouvent dans le dossier `Lizenzen`.
