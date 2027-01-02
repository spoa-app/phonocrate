# PhonoCrate 0.58.0

Salva i CD audio su Windows 10 e 11 (64 bit) come FLAC, MP3 o entrambi, con tag, copertine e nomi dei file a scelta. La scheda **DVD** salva i DVD.

## Primi passi

1. Scarica `PhonoCrate-…-Setup.exe` dalla [pagina delle versioni](https://github.com/spoa-app/phonocrate/releases/latest) e avvialo. Non servono diritti di amministratore. Se preferisci non installare nulla, estrai il file ZIP e fai doppio clic su `PhonoCrate.exe`.
2. Se Windows mostra «PC protetto da Windows», fai clic su **Ulteriori informazioni** e poi su **Esegui comunque**. L'avviso compare perché il programma non è firmato. Il checksum (SHA-256) nella pagina delle versioni ti dice se il file scaricato è autentico.
3. Scegli cartelle e formati nelle **Impostazioni**. Se non cambi nulla, FLAC e MP3 finiscono in `PhonoCrate`, nella tua cartella Musica.
4. Inserisci un CD audio.

## Installare, aggiornare, rimuovere

Il programma di installazione mette PhonoCrate in `%LOCALAPPDATA%\Programs\PhonoCrate` per il tuo account Windows, con una voce nel menu Start e, se vuoi, sul desktop. Lascialo lì: in cartelle come `C:\Program Files` l'aggiornamento integrato non può sostituire nulla.

- **Aggiornare a mano:** avvia il programma di installazione della nuova versione. Riconosce l'installazione esistente e sostituisce solo il programma. Se PhonoCrate è ancora aperto, propone di chiuderlo.
- **Se finora usavi lo ZIP:** il programma di installazione trova quella copia e propone di sostituirla. Collegamenti, avvio automatico e impostazioni vengono trasferiti, i vecchi file del programma vengono eliminati, i tuoi file nella cartella restano. Se si trova in `C:\Program Files`, Windows chiede una volta i diritti di amministratore.
- **Rimuovere:** nelle impostazioni di Windows, in App. Impostazioni, raccolta e musica restano.

## Lingua

Il programma è disponibile in 48 lingue: tutte le 24 lingue ufficiali dell'UE, oltre a romancio, svizzero tedesco, norvegese, ucraino, turco, arabo, ebraico, giapponese, afrikaans, islandese, lussemburghese, catalano, gallese, albanese, serbo, macedone, cinese semplificato, coreano, hindi, russo, persiano, vietnamita, indonesiano e filippino. In arabo, ebraico e persiano le finestre vanno da destra a sinistra. Il programma di installazione propone la lingua di Windows e lì puoi sceglierne un'altra. Senza installazione il programma segue Windows; se la lingua non è disponibile, usa l'inglese. Puoi cambiarla in Impostazioni, Uscita, in cima. Poi il programma si riavvia.

Se una traduzione suona male, puoi migliorarla tu: **Apri i file di lingua**, accanto alla scelta della lingua, mostra la cartella apposita, con un modello di tutti i testi e una breve spiegazione. Lì puoi anche aggiungere una nuova lingua. Questo manuale esiste in italiano, tedesco, inglese, francese, spagnolo, portoghese e maltese; in tutte le altre lingue si apre quello inglese. Lo trovi nel file ZIP e in Impostazioni, Aiuto e info, **Apri il manuale**; il pulsante lo mostra nel browser. «Novità» esiste solo in tedesco. I segnaposto come `{titel}` e le cartelle «Alte Fassungen» (vecchie versioni) e «PhonoCrate-Protokolle» (registri) si chiamano allo stesso modo in ogni lingua, così una raccolta resta coerente anche dopo il cambio.

## Provare senza CD

Nel prompt dei comandi, nella cartella del programma:

- `PhonoCrate.exe --demo` simula un CD conosciuto.
- `PhonoCrate.exe --demo-unbekannt` simula un CD sconosciuto. Come artista scrivi per esempio «Die Demoband».

La demo salva file veri nella cartella dei CD estratti e usa dati inventati.

## Che cosa succede quando inserisci un CD

- **Corrispondenza chiara:** il programma scarica dati e copertina, salva tutto ed espelle il CD. Poi puoi inserire il successivo. Dopo l’espulsione, l’ultimo CD letto resta visibile finché non ne inserisci uno nuovo. Così puoi correggerlo subito: cambia artista, album, numero del CD o titoli, oppure cerca in internet, poi **Scrivi i tag**. Questo cambia tag, nomi dei file e cartella. Finché qualcosa non è salvato, il CD successivo aspetta. Per disattivarlo: Impostazioni, **Unità**.
- **Nessuna corrispondenza, o nessuna sicura:** non salva nulla e ti avvisa con un suono. Scrivi l'artista e/o l'album e premi Invio. Se un album trovato corrisponde per numero e durata delle tracce, il resto è automatico. Altrimenti scegli l'edizione giusta dall'elenco e fai clic su **Salva**.
- **Codice a barre invece del nome:** scrivi il numero sotto il codice a barre nel campo **Codice a barre** e premi Invio. Va bene anche un lettore portatile che funziona come una tastiera, persino se il cursore è su artista o album. La ricerca usa MusicBrainz. Non tutti i CD hanno lì il codice a barre; in quel caso cerca per nome.
- **Scansionare il codice a barre:** **Scansiona**, accanto al campo, apre una finestra con due possibilità. **Webcam:** tieni davanti il retro della custodia; la finestra si chiude appena il numero è riconosciuto. **Telefono:** scansiona il codice QR con l'app fotocamera e, nella pagina che si apre, fotografa il codice a barre. La finestra resta aperta per i CD successivi. Non devi installare nulla, ma PC e telefono devono essere nello stesso Wi-Fi. Se il firewall di Windows lo chiede, consenti le reti private. Le immagini vengono analizzate solo sul tuo PC e non vengono salvate.
- **Discogs come seconda fonte:** se MusicBrainz non trova nulla di sicuro per un codice a barre o un nome, il programma chiede a Discogs. Ti servono un account gratuito e una chiave personale: **Impostazioni > Dati dei titoli > Ottieni chiave**, fai clic su “Generate new token” su Discogs e incollala. Non devi creare un'applicazione. Senza chiave o senza la spunta Discogs resta disattivato. Da lì arrivano solo i dati dell'album, non le copertine. Un link sopra l'elenco delle tracce indica quando i dati vengono da Discogs.
- **Introvabile:** scrivi i titoli a mano e fai clic su **Salva**. Se MusicBrainz non conosce ancora il CD, compare **Aggiungi a MusicBrainz**: si apre il browser con i dati già compilati, li controlli e li invii lì tu con un account gratuito. Solo CD originali acquistati, niente CD masterizzati né copie, e solo dati dalla copertina o dal CD. Guarda prima se l'album c'è già. Se MusicBrainz non risponde, la finestra offre **Controlla di nuovo**. Appena cambi qualcosa, la riga **Edizione** sparisce. **Mostra di nuovo i risultati** la riporta, e quello che hai scritto è lì come **Dati propri**. Se manca la copertina, **Cerca copertina** apre Cover Art Archive e Google Immagini con i tuoi dati. Oppure trascina un'immagine dal browser o da Esplora file sull'area della copertina, va bene anche **Ctrl+V**. **Ritaglia** ne fa un quadrato senza bordi; nella collezione si trova nella copertina grande e sotto **Modifica**.
- **Errori di lettura:** il CD resta nell'unità e la traccia interessata è segnata nell'elenco delle tracce e nel registro. L'album compare poi nell'elenco **Da completare**. Se l'unità si blocca su una traccia per cinque minuti in tutto, si passa alla successiva. **Espelli** funziona anche durante la lettura e la annulla.
- **Protezione anticopia:** dal 2000 ci sono stati CD con un indice volutamente sbagliato. Il programma li segnala e non li legge. Se un CD o DVD non è leggibile, si apre una finestra con il motivo e il pulsante **Espelli**. Non ferma nulla e non toglie la tastiera agli altri programmi. Si disattiva nelle impostazioni, scheda dell’unità.
- **Tracce nascoste:** Alcuni CD hanno prima della prima canzone della musica che nessun lettore mostra. Il programma la cerca e la salva come traccia 0. Non tutte le unità riescono a leggere quel punto. Se deselezioni la traccia, poi non risulta mancante.
- **Vecchi CD con pre-enfasi:** Alcuni CD, soprattutto degli anni ottanta, hanno gli alti esaltati, che solo i lettori CD riabbassano. Il programma lo riconosce e lo corregge al salvataggio. Il confronto avviene prima, con i dati invariati.
- **Video musicali:** alcuni CD musicali contengono anche video. Il programma li salva accanto alla musica, come originale, come MP4 o entrambi. Prima puoi cambiare il nome, e nella raccolta puoi guardare il video. Si sceglie nelle impostazioni, scheda dell’uscita. MP4 richiede ffmpeg.

In Impostazioni, Unità, puoi disattivare il salvataggio automatico. Lì puoi anche scegliere di salvare senza domande i CD sconosciuti, per aggiungere i tag più tardi.

Quando inserisci un disco, la finestra principale passa alla scheda **CD** o **DVD**, purché nell'altra non ci sia nulla in corso o non salvato. Questo e gli ultimi due punti si disattivano sempre in Impostazioni, Unità.

## Molti CD di seguito: modalità in serie

Spunta **Modalità in serie** in alto nella finestra principale. Il programma legge allora ogni CD senza fare domande e lo espelle, anche se qualcosa non è chiaro. Quando la attivi, il cassetto si apre se nell'unità non c'è un CD. Resta attiva finché non la disattivi.

I CD dubbi si raccolgono nell'elenco **Da completare**. Il pulsante compare appena c'è qualcosa:

- **Mancano artista e titolo:** la musica è già salvata, per ora in «Artista sconosciuto». Fai clic su **Aggiungi titoli**, cerca l'album e fai clic su **Scrivi i tag**. File e cartelle ricevono allora i nomi giusti. Il CD non serve.
- **Tracce incerte:** pulisci il CD e inseriscilo di nuovo. Il programma lo riconosce e rilegge solo quelle tracce.

Gli album completati spariscono da soli. L'elenco funziona anche senza la modalità in serie e si trova in `nacharbeiten.json`, accanto alle impostazioni.

Se il programma non riesce a scrivere, per esempio perché il disco è pieno, il CD resta nell'unità e la serie si ferma.

## Raccolta

Gli artisti sono a sinistra, con i loro album accanto; l'album scelto, con copertina e tracce, è a destra, oppure sotto nelle finestre strette. Se sono selezionati più album, a destra compaiono le tracce di tutti, un album sotto l'altro. I pulsanti in basso valgono per gli album selezionati o, se selezioni tracce a destra, solo per quelle. Tutto ciò che riguarda l'intera raccolta si trova in **Altre azioni**: Importa vecchia musica, Trasferisci sul lettore, Confronta i doppioni, Aggiungi copertine mancanti, Esporta elenco. Sopra l'elenco scegli l'ordine: **Per artista**, **Per titolo dell'album** o **Per anno**.

Fai clic su un artista a sinistra per vedere solo i suoi album, o su **Tutti gli artisti** per rivederli tutti. Sopra l'elenco puoi passare a **Compositori**, per esempio per la musica classica. Il programma lo ricorda per ogni categoria. Gli album senza questo dato sono sotto **Senza compositore**; inseriscilo lì con **Modifica**, anche per più album alla volta. Per vedere solo gli album, scegli in alto a destra **Album** invece di **Artisti e album**. La volta dopo la raccolta si apre allo stesso modo.

La raccolta è una finestra a sé, con un suo posto nella barra delle applicazioni. Se chiudi la finestra principale, la raccolta resta aperta e la musica continua. **Mostra la finestra principale**, tra le altre azioni, la riporta, e così anche l'inserimento di un CD o DVD. Il programma termina quando entrambe le finestre sono chiuse. Lo cambi nelle impostazioni, prima scheda, con **Raccolta in una finestra propria**. Con **Apri la raccolta all'avvio** è subito presente. Le **impostazioni** si aprono qui con la rotella in alto a destra, come nella finestra principale.

Il pulsante **Raccolta** mostra tutti i CD nella cartella della raccolta. La ricerca trova anche parti di parole in titolo, artista, album, genere e anno. Più parole restringono il risultato, gli accenti non contano. Puoi anche limitare gli anni e passare da **Album** a **Singole tracce**. L'elenco **Tutti i CD** sotto la ricerca mostra che cosa manca e in quanti CD. Scegli una voce per vedere solo quelli; con **Seleziona tutto** e **Modifica** li cambi in una volta:

- **Senza copertina:** non c'è un'immagine né nella cartella né nella musica.
- **Incompleti:** mancano file musicali.
- **Doppioni:** lo stesso CD o lo stesso album è salvato più volte. Decidi tu cosa farne, vedi sotto.
- **Senza anno**, **Senza genere:** all'album manca questo dato.
- **Senza dati:** mancano ancora artista e titoli.
- **Letti con incertezza:** almeno una traccia non si è potuta leggere in modo sicuro o è diversa da tutte le copie conosciute.
- **Con perdita:** Questi album esistono solo in MP3 o in un formato simile.
- **Qualità bassa:** Almeno un brano è così compresso che si sente.

Ogni album e ogni brano mostrano la qualità, da **originale confermato** (altre persone hanno letto gli stessi dati dallo stesso CD) a **bassa**, passando per **senza perdita**, **ottima** e **buona**, insieme al formato e al bitrate. Passa il mouse su un album per vederla brano per brano. Il programma legge i dati tecnici del file: non può sapere se un file FLAC era prima un MP3. Solo l'originale confermato ha un'origine certa.

La finestra può restare aperta durante l'estrazione. Mostra solo i CD che questo programma ha salvato o importato, perché li riconosce dal loro `cd-info.json`.

Tutto si trova in un database SQLite, `sammlung.db`, accanto alle impostazioni. Puoi scegliere un'altra cartella durante l'installazione o in Impostazioni, Uscita; un database esistente viene spostato con lei. Usa un disco di questo PC, non un'unità di rete: se la connessione cade, il database può danneggiarsi. Puoi aprirlo con programmi come DB Browser for SQLite, ma non modificarlo: fanno fede i file `cd-info.json` nelle cartelle degli album. Se elimini il database, il programma lo ricostruisce al prossimo avvio.

Se la cartella della raccolta non è raggiungibile, per esempio perché il NAS è spento, la raccolta mostra l'ultimo stato conosciuto.

**Esporta elenco** salva tutta la raccolta o il risultato della ricerca come PDF da stampare e inviare, oppure come tabella (CSV) per Excel. Scegli se contiene solo gli album o anche tutte le tracce, e se è indicata la qualità. Le cartelle ci sono solo se metti la spunta: rivelano dove si trova la tua musica, quindi lasciale fuori se passi l'elenco ad altri.

**Cerca copertina:** se manca la copertina, accanto all'album scelto compaiono **Cerca copertina** e **Scegli immagine dal PC**. La ricerca mostra copertine da Internet per l'artista e l'album, anche di edizioni diverse. Se non trova nulla, accorcia il titolo. L'immagine scelta va nella cartella e nei file musicali, tutto il resto non cambia. Se nessuna va bene, **Cerca immagini su Google** apre il browser con artista e album. Lì fai clic destro sull'immagine, scegli «Copia immagine» e fai clic nel programma su **Incolla immagine** oppure premi Ctrl+V. Puoi anche trascinare nella finestra l'immagine dal browser o un file immagine. Le immagini della rete possono essere protette dal diritto d'autore.

**Unifica le grafie:** se un artista, un album o un titolo compare nella raccolta con grafie diverse, come «AC-DC» e «ACDC», il pulsante **Grafie** sopra l'elenco mostra il numero di proposte. Lì vedi le grafie con la copertina e il numero di album. Un clic fissa quella giusta, oppure ne scrivi un'altra, per esempio «AC/DC». Nel dubbio vale ciò che c'è scritto sulla copertina. **Controlla su internet** chiede a MusicBrainz e Wikidata. Poi il programma unifica tutti gli album in background, e la grafia vale anche per i nuovi CD e la musica importata. In **Fissate** la modifichi o la elimini e annulli le modifiche. Ogni quanto il programma cerca nuove differenze si imposta in Impostazioni, Dati dei titoli, alla voce **Controlla le grafie**, anche «Mai». Da solo cambia soltanto ciò che hai fissato. File e cartelle mantengono il nome, a meno che tu non spunti **Rinomina file e cartelle secondo lo schema**. Vengono controllati anche gli errori di battitura come «Alanis Morrisette» e il compositore. Nella finestra principale e durante la modifica, il programma chiede già sotto il campo dell'artista, per esempio: Intendevi «Alanis Morissette»? Per farlo invia il nome a MusicBrainz, se attivato. Cambia qualcosa solo se confermi. Se cambi l'artista dell'album, i brani con lo stesso nome lo seguono.

**Raccolte:** a seconda della fonte, gli album di più artisti riportano «Various», «VA», «Diverse» o simile. Quando estrai, importi e modifichi, il programma lo trasforma sempre in «Various Artists», nei tag, nel nome della cartella e nella collezione. Gli artisti dei singoli brani restano. Nelle impostazioni, scheda dei dati dei titoli, puoi disattivare **Un solo nome per le raccolte** o scrivere un altro nome. Il programma non cambia da solo gli album già nella collezione, li propone sotto **Grafie**.

**Cartella:** accanto all'album scelto c'è la cartella in cui si trovano i file. Un clic la apre.

**Gli album con più CD** compaiono nell'elenco come un solo album, con i CD separati a destra. Se i file hanno nomi diversi dall'impostazione, un pulsante accanto all'album li rinomina, dopo un'anteprima. Per tutta la raccolta usa **Uniforma numerazione** in **Altre azioni**. La ridenominazione avviene in background, puoi continuare ad ascoltare musica e a leggere CD. Puoi annullarla: gli album finiti restano così, gli altri sono invariati. Se l'unità sparisce a metà, il programma ripristina l'album iniziato al prossimo avvio. Le playlist si aggiornano.

**CD divisi:** se le tracce di un CD sono nella raccolta come due album, per esempio da 1 a 14 e da 15 a 17, **Unisci** ne rifà uno solo. Se i CD di un album hanno titoli leggermente diversi, **Uniforma i titoli dell’album** li uniforma.

**Copertina grande:** un clic sulla copertina la mostra in grande, con un link per cercare l'album su internet. Per i brani singoli, **Cerca copertina** vale per una canzone.

**Aggiungi copertine mancanti:** la copertina si trova in ogni cartella di album come `cover.jpg` e `folder.jpg`, perché i lettori cercano nomi diversi. Il pulsante aggiunge i file mancanti agli album più vecchi e non cambia quelli esistenti. I nomi si scelgono in Impostazioni, Copertina. Se un'immagine scaricata supera i 600 KB, il programma prende da solo la versione più piccola.

**CD doppi:** se inserisci un CD già salvato per intero, senti un suono di avviso e il programma ti dice dove si trova. Non viene letto di nuovo. Se vuoi rileggerlo comunque, imposta «Il file esiste già» su «Sovrascrivi».

## Confrontare i doppioni

**Confronta i doppioni** nella finestra **Raccolta** mostra uno accanto all'altro CD, album e brani salvati più volte, con cartella, dimensione, formato e qualità. Dove c'è una differenza chiara compare un consiglio. Non è selezionato nulla: decidi tu per ogni versione se resta, si sposta o viene eliminata. Una versione resta sempre nella raccolta, e il programma controlla prima che ci sia davvero.

- **Sposta:** la versione va in una cartella a tua scelta fuori dalla raccolta.
- **Eliminare:** i file vanno nel cestino. Sulle chiavette USB sono persi per sempre. Sulle unità di rete possono essere persi per sempre, a meno che il NAS abbia un proprio cestino.

**Versioni:** se un album è salvato più volte, **Confronta le versioni** accanto apre solo le sue versioni. **Segui il consiglio** tiene la versione consigliata e segna le altre da riordinare: vanno nel cestino, o vengono spostate dove non c'è. Solo **Riordina** lo esegue, dopo una domanda. Sotto ci sono i brani delle versioni affiancati, così come si trovano davvero nelle cartelle, con durata e qualità. Le differenze e i brani mancanti sono in grassetto. Nell'elenco di tutti i doppioni li mostra **Confronta i brani**. Ciò che si adatta meglio è in verde chiaro e ha un segno di spunta.

Un brano presente in un album e in un best of non conta come doppione. Per vedere anche questi brani, spunta **Mostra anche i brani presenti in più album, per esempio in un best of**. Se ne elimini uno, quell'album non è più completo; il programma lo segnala. Ciò che è stato fatto è annotato in `PhonoCrate-Protokolle`.

## Musica classica, colonne sonore e audiolibri

Il programma divide gli album nei settori **Musica**, **Classica**, **Colonne sonore**, **Audiolibri**, **Suoni della natura** e **Suoni ed effetti**. Si basa sul genere, per i CD anche su MusicBrainz, e considera audiolibri i file M4B. Tutto resta in una sola raccolta, dove puoi mostrare un singolo settore. Se il programma sbaglia, cambia il **Settore** nella finestra principale o in **Modifica**, anche per più album insieme. Se scegli tu il settore, il programma inserisce anche il genere corrispondente, per esempio «Audiolibro». Va al primo posto, i generi esistenti restano dopo, separati da un punto e virgola, e le voci senza significato come «misc» vengono tolte. Se cambi di nuovo settore, sparisce. In Impostazioni, **Settori**, scegli per ogni settore quale genere inserire e se inserirlo. Se il programma riconosce da sé il settore e il genere della fonte non corrisponde, quello adatto viene messo davanti: per una colonna sonora «Classical» diventa «Colonne sonore; Classical».

**Generi come etichette:** Nella finestra principale e sotto **Modifica** ogni genere appare come etichetta. Scrivine uno e premi Invio per aggiungerlo, la ✕ lo toglie, e sotto ci sono i generi più frequenti della tua raccolta da cliccare. Il primo è il genere principale ed è colorato; un clic su un altro lo mette davanti. Nella raccolta, un clic su un genere accanto alla copertina mostra tutti gli album di quel genere.

**Settori tuoi:** in Impostazioni, **Settori**, ne crei di tuoi, per esempio per le canzoni per bambini. Puoi rinominare, ordinare e disattivare tutti i settori tranne Musica, e rimuovere i tuoi. Con le **Parole chiave** il programma classifica da solo: contano nel genere e come parole intere nel titolo dell'album. Un genere conosciuto viene prima del titolo, quindi una colonna sonora di «Star Trek» resta tra le colonne sonore. Ciò che imposti a mano resta sempre. Se rimuovi un settore, il programma chiede in quale altro mettere i suoi album. I file restano dove sono.

**Cartelle proprie:** all'inizio tutti i settori usano le stesse cartelle. In Impostazioni, **Settori**, assegni a ogni settore la sua, per esempio `Classica/{komponist}/{album}`. Si trova dentro la raccolta. Vale per i nuovi album. Quelli esistenti si spostano quando li selezioni e li salvi con **Modifica**; prima vedi un'anteprima.

**Gli audiolibri** si importano come la vecchia musica. I file M4B restano invariati e conservano i capitoli. Se mancano i numeri di traccia, vale l'ordine dei nomi dei file. Le playlist riempite con regole contengono audiolibri solo se indichi il loro genere. Nel campo **Letto da** ci sono i narratori, separati da virgole. Appare solo per gli audiolibri, nella finestra principale, sotto **Modifica** e nella collezione, e la ricerca li trova. L'artista resta l'autore. Viene salvato in un campo proprio del file (`NARRATOR`) e, se è libero, nel campo compositore, perché alcuni lettori di audiolibri guardano solo lì. Se negli album della collezione manca il narratore, aiuta **Cerca narratori**, accanto all'album o in **Altre azioni** per tutti. Scegli un suggerimento da internet o leggi il nome sulla copertina grande. Nulla viene salvato prima dell'anteprima.

## Modificare tag e copertine

Seleziona un album nella **Raccolta**, o più di uno con Ctrl e Maiusc, e fai clic su **Modifica**. Funziona anche con singole tracce, se in alto passi a **Singole tracce**.

**Riconosci dal suono:** se i titoli mancano o sono sbagliati, fai clic su **Riconosci dal suono** nella finestra **Modifica**. Il programma ascolta i primi due minuti di ogni titolo e interroga il servizio AcoustID. Vedi tutte le proposte, quelle sicure sono già spuntate, e scegli che cosa applicare. Se più titoli si trovano insieme in un album, propone anche l’album. Come sempre si salva solo dopo l’anteprima. AcoustID richiede a ogni utente una chiave propria gratuita, il programma la chiede la prima volta. Il servizio di solito non conosce la musica registrata da te.

**Annulla modifica:** Dopo una modifica compare in basso il pulsante **Annulla modifica**. Ripristina tag, nomi dei file, cartelle e copertine di tutti gli album di quella modifica, anche se erano molti. Vale per l’ultima modifica e finché il programma è aperto.

**Senza passare dalla raccolta:** trascina la cartella di un album o i suoi file da Esplora file sulla finestra principale o sulla raccolta. Funziona anche con gli album ancora nella cartella dei CD copiati. Nella cartella serve il file `cd-info.json`. Se la cartella è altrove, per esempio su una chiavetta, cambiano solo tag e nomi dei file e la cartella mantiene il suo nome.

- **Campi comuni:** artista, album, anno e genere valgono per tutti gli album selezionati. Dove sono diversi compare «‹mantieni›» e ogni album conserva il suo valore. «‹svuota›» toglie anno o genere. L'elenco a discesa contiene i valori già in uso.
- **Tracce:** nell'elenco cambi numeri, titoli e artisti uno per uno. **Inserisci** imposta un artista per tutte le tracce dell'elenco. Se cambi l'artista dell'album, cambiano anche le tracce dello stesso artista, gli ospiti restano.
- **Unire più CD:** selezionali, dai a tutti lo stesso nome di album e spunta **Numera i CD in quest'ordine**. Conta l'ordine dell'elenco.
- **Copertina:** un'immagine scelta sostituisce la copertina di tutti gli album selezionati. Per un solo album il programma può cercare in Internet.
- **Rinominare:** file e cartelle ricevono nomi secondo il tuo schema. Senza la spunta cambiano solo i tag. Se hai lo stesso CD due volte, il secondo riceve una cartella propria che finisce con «(2)».

**Anteprima** mostra ogni modifica con il valore vecchio e quello nuovo e i nomi dei file vecchi e nuovi. Solo **Salva** le scrive. Che cosa è cambiato si legge poi in una tabella nella raccolta, in `PhonoCrate-Protokolle`.

Album, anno, genere, compositore, settore e copertina valgono sempre per un album intero, non per singole tracce. Gli altri tag, come il commento, restano invariati. Per quelli c'è Mp3tag.

## Ascoltare musica

Nella **Raccolta** seleziona album o tracce e fai clic su **Riproduci**. Va bene anche un doppio clic. Un doppio clic su una traccia riproduce l'album da lì, e la traccia in corso è contrassegnata. La barra in basso mostra ciò che è in riproduzione, con pausa, avanti, casuale, ripeti e volume.

- **Coda:** la apre il pulsante con le linee nella barra. Trascinaci album o tracce con il mouse e cambiane l'ordine, oppure usa i pulsanti e il tasto Alt con le frecce.
- **Dissolvenza:** imposta fino a 12 secondi nella coda. Se è disattivata, le tracce si susseguono senza pausa, come serve per gli album dal vivo e la musica classica.
- **Visualizzazione della musica:** sopra la barra nella raccolta, con due lancette come su una piastra a cassette, con barre per altezza dei suoni o come forma d'onda. Verde è normale, arancione forte, rosso vicino al limite. Un clic sul titolo la comprime.
- **Equalizzatore:** anch'esso sopra la barra, all'inizio compresso e disattivato. Dieci cursori da 31 Hz a 16 kHz, modelli pronti come **Aumenta i bassi** o **Classica** e i tuoi. Un doppio clic riporta un cursore a zero. Con **In base al settore** il modello cambia da solo, per esempio per gli audiolibri. Cambia solo ciò che senti, mai i file, e abbassa il volume perché nulla distorca. Nell’equalizzatore scegli 5, 10, 15 o 31 bande e, se vuoi, inserisci le tue in **Frequenze**.
- **Di lato invece che in basso:** In Impostazioni, **Vista**, metti l'indicatore e l'equalizzatore a sinistra o a destra, ciascuno per conto suo. Se la finestra è troppo stretta, restano in basso.
- **Fare spazio:** Un clic sull’intestazione comprime interpreti, album, copertina o brani in una striscia sottile, il clic successivo li ripristina. **Compatto** lascia solo album e brani, **Mostra tutto** ripristina tutto.
- **Vedere meno:** Nelle impostazioni, in **Visualizza**, togli la spunta a tutto ciò che non ti serve nelle finestre oppure fai clic su **Solo l’indispensabile**. Le funzioni restano, sparisce solo la visualizzazione. Avvisi ed errori li vedi sempre.
- **Che cosa viene dopo:** nella raccolta e nella coda la traccia in corso è verde e porta un ▶. La successiva è giallo chiaro (+1), quella dopo giallo più scuro (+2), la terza arancione chiaro (+3). Anche l'Auto-DJ stabilisce in anticipo le tre successive, appena ne conosce il tempo. Se sposti qualcosa, l'ordine cambia subito.
- **Auto-DJ:** si attiva con il pulsante delle cuffie nella barra. Sceglie dalla coda la traccia con il tempo più adatto, regola il tempo fino all'8 % senza cambiare l'intonazione e mixa le due a ritmo. Poi la traccia torna al proprio tempo. Ciò che sposti tu resta al suo posto. Se nessun tempo è adatto o il ritmo non è chiaro, fa una semplice dissolvenza. La prima volta determina il tempo in background, pochi secondi per traccia. Non modifica i file musicali, solo l'ordine della coda.
- **Due piatti:** il pulsante con i due dischi nella barra li apre, per mixare da te. Trascina brani dalla raccolta o dalla coda sul piatto A e sul piatto B. Al primo caricamento il programma calcola tempo, battuta e forma d'onda. In alto le due forme d'onda scorrono una sopra l'altra: il blu è il basso, il grigio il resto, le linee intere segnano l'inizio di ogni battuta, i trattini gli altri colpi. **A tempo** prende tempo e battuta dall'altro piatto, l'altezza del suono non cambia. A mano cambi il tempo fino al 16 %, un doppio clic sul cursore lo ripristina. Con il cursore di dissolvenza passi da un piatto all'altro, **Passa all’altro** lo fa in 8 secondi. I piatti e il lettore normale non suonano mai insieme. Se chiudi la finestra, la musica si ferma. Non c'è il preascolto in cuffia.
- **Senza modalità DJ:** se non vuoi vedere né Auto-DJ né piatti, togli la spunta a **Mostra la modalità DJ** nelle impostazioni, in **Visualizza**.
- **Stesso volume per tutte le tracce:** il programma misura ogni traccia al primo ascolto e salva il risultato accanto alle impostazioni. Non modifica i file musicali. Un album riprodotto in ordine conserva i passaggi piano e forte.
- **Formati:** il programma riproduce da solo FLAC, MP3, OGG, Opus, WAV e AIFF. Per M4A, M4B, WMA e altri serve ffmpeg.

Se l'unità di rete si interrompe per un attimo, di solito la traccia in corso continua, perché è già in memoria.

## Playlist

Nella finestra **Raccolta**, **Playlist** apre le tue playlist. Ce ne sono due tipi:

- **A mano:** seleziona album o tracce e fai clic su **Aggiungi alla playlist**. Cambia l'ordine con **Sposta su** e **Sposta giù**.
- **Riempi secondo regole:** indica genere, anni o parole, per esempio rock dal 1980 al 1989. La playlist contiene allora tutte le tracce corrispondenti e aggiunge da sola quelle nuove.

Ogni playlist è un file M3U8 nella cartella `Playlists` della raccolta. VLC e altri lettori lo aprono. **Riproduci** la riproduce in PhonoCrate e **Apri in un altro lettore** la apre nel programma predefinito di Windows. Se rinomini le tracce o le sostituisci con una versione migliore, il programma aggiorna le playlist.

**Trasferisci sul lettore** porta con sé le playlist e le salva sul lettore come `.m3u`, perché Bluesound cita solo questa estensione. Poi fai reindicizzare il lettore. Non è ancora stato provato su un Bluesound Vault.

## Estrarre in A, raccogliere in B

In Impostazioni, Uscita, ci sono due cartelle: **Salva i CD estratti in** e **Cartella della raccolta**. Se la seconda è vuota, la cartella è la stessa. Così puoi estrarre in fretta sul disco locale e tenere la raccolta sul NAS.

Se le cartelle sono diverse, nella finestra **Raccolta** compare un pulsante per **aggiungere i CD estratti** appena c'è qualcosa in attesa. Mostra un'anteprima e copia i CD nella raccolta con verifica, checksum e registro. I file locali restano finché non li elimini tu. In entrambi i casi il programma avvisa se un CD c'è già. Nessuna delle due cartelle può trovarsi dentro l'altra.

«Backup della raccolta» e «Trasferisci sul lettore» partono sempre dalla raccolta.

## Salvare i DVD

La scheda **DVD** trasforma i DVD video in file MP4 e i DVD di dati in file ISO. Quando inserisci un DVD, il programma passa a quella scheda e comincia, se «I nuovi DVD vengono salvati subito» è attivo. Cartella di destinazione, formati e qualità si trovano lì, in **Impostazioni**.

- Il programma riconosce i DVD protetti dalla copia e li segnala. Non li salva, nemmeno come ISO o cartella, perché dovrebbe aggirare la protezione.
- Prima del salvataggio scegli con le caselle quali titoli diventano MP4 o MKV e, se vuoi, dai loro nomi di file tuoi. I titoli brevi all’inizio non sono selezionati. ISO e cartella contengono sempre l’intero DVD. Il salvataggio automatico usa la selezione iniziale.
- **Leggi DVD** fa ripartire il DVD inserito, **Espelli** apre il cassetto.
- Se l’unità non risponde durante la lettura, puoi scegliere in ogni momento **Annulla** o **Espelli**. Se per 60 secondi non arriva nulla dal disco, il programma si ferma da solo e dice il motivo. Il tempo si cambia nelle impostazioni dei DVD, nella parte avanzata.
- Se la cartella esiste già o il DVD è già salvato, decide l'impostazione. Con **Chiedi** il programma attende la tua risposta. Alle impostazioni DVD arrivi anche con l'ingranaggio.
- Finché viene letto un CD o la modalità in serie è attiva, il riconoscimento dei DVD è sospeso. Al contrario, i CD aspettano mentre si salva un DVD.
- Per MP4 ci sono due funzioni in più, entrambe disattivabili nelle impostazioni dei DVD. **Movimento fluido** porta concerti e registrazioni televisive a 50 immagini al secondo invece di 25, i film per il cinema restano come sono. **Conserva anche l'audio originale** aggiunge accanto alla traccia stereo l'audio del DVD senza perdita, anche surround. Questa seconda traccia la scegli nel lettore.
- Per MP4 serve ffmpeg, vedi sotto.

## Aggiornamenti

In Impostazioni, **Aggiornamenti**, vedi se c'è una nuova versione e che cosa cambia. Il pulsante di aggiornamento la scarica da GitHub, verifica il checksum e sostituisce `PhonoCrate.exe`. Impostazioni e raccolta restano. Il programma controlla all'avvio e poi ogni sei ore. Finché c'è una nuova versione, la rotella e la scheda **Aggiornamenti** sono colorate. Non installa nulla da solo. Il programma si apre una volta sola: un secondo avvio porta in primo piano la finestra già aperta. Dopo un aggiornamento, in alto nella finestra principale appare **Riavvia ora**. Se qualcosa è ancora in corso, il programma aspetta che finisca.

Se una nuova versione non parte, la precedente si trova accanto come `PhonoCrate.alt.exe`.

## Prima «CD-Ripper»

Fino alla versione 0.12.0 il programma si chiamava CD-Ripper. Se il file del programma si chiama ancora `CD-Ripper.exe`, al prossimo avvio diventa `PhonoCrate.exe`. L'avvio automatico e i collegamenti sul desktop, nel menu Start e nella barra delle applicazioni vengono adattati. I collegamenti in altri posti vanno creati di nuovo.

Dalla versione 0.15.0 anche le cartelle si chiamano PhonoCrate. Al primo avvio `%APPDATA%\CdRipper` e `%LOCALAPPDATA%\CdRipper` vengono rinominate e le impostazioni restano. Una cartella `CD-Ripper` nella tua cartella Musica resta e continua a essere usata. Se una di queste è in uso, resta com'è e il prossimo avvio ci riprova. Nella raccolta `CD-Ripper-Protokolle` diventa `PhonoCrate-Protokolle`. I backup conservano il loro file `cd-ripper-sicherung.json`. Tutte le altre cartelle che hai scelto restano come sono.

## ffmpeg

Il programma gratuito ffmpeg converte vecchi formati musicali e film in DVD. Per estrarre i CD non serve. Non fa parte del pacchetto:

- Se sul PC c'è già un ffmpeg adatto, il programma lo trova e lo usa. Cerca accanto a `PhonoCrate.exe`, nel percorso di ricerca di Windows, in winget, Chocolatey e Scoop e nelle cartelle dei programmi. Le versioni ridotte senza i formati necessari vengono ignorate.
- Altrimenti lo scarichi con un clic (39 MB, poco più di 100 MB una volta estratto): dove manca, oppure in Impostazioni, **Aggiornamenti**. La fonte è il pacchetto [imageio-ffmpeg](https://pypi.org/project/imageio-ffmpeg/) con la versione per Windows di [gyan.dev](https://www.gyan.dev/ffmpeg/builds/). Checksum e avvio vengono controllati prima di sostituire una versione più vecchia. Poi si trova in `%LOCALAPPDATA%\PhonoCrate\ffmpeg`.
- In **Aggiornamenti** vedi versione e posizione, e se dell'ffmpeg scaricato ne esiste una più recente. Il programma non cambia un ffmpeg installato altrove.

## Importare vecchia musica

Porta nella tua raccolta la musica di vecchie cartelle, per esempio di un Bluesound Vault o di un disco di backup.

1. Apri la **Raccolta** e fai clic su **Altre azioni**, **Importa vecchia musica**.
2. Come destinazione indica la cartella della nuova raccolta, per esempio `\\NAS\Musica\Raccolta`. Non può essere la stessa di una vecchia cartella. Il programma la ricorda.
3. Aggiungi una o più vecchie cartelle, anche percorsi di rete, e fai clic su **Crea anteprima**. Questo passo legge soltanto.
4. Controlla l'anteprima. La spunta decide che cosa viene incluso. Passa il mouse su un album per vedere i nomi dei file vecchi e nuovi.
5. Fai clic su **Copia**.

Che cosa significa l'anteprima:

- **Pronti:** ci sono tutti i dati. L'album viene copiato, rinominato e provvisto di tag. Se manca qualcosa, il programma lo cerca in Internet. I dati esistenti restano.
- **Doppioni:** l'album è già nella raccolta, o in una versione migliore in una delle vecchie cartelle. FLAC viene prima di MP3, completo prima di incompleto. Non viene copiato né eliminato. Se nelle impostazioni è attivo MP3, le versioni MP3 esistenti vengono incluse oltre a FLAC.
- **Versione migliore:** L'album esiste già, ma qui suona meglio. L'anteprima mostra la qualità di entrambe le versioni e un consiglio, e la casella è spuntata. La copia sostituisce solo i brani migliori; tag, nomi dei file e copertina della raccolta restano. I file precedenti vanno nella cartella `PhonoCrate-Ersetzt` della raccolta, ordinati per data. Puoi svuotarla a mano.
- **Dubbi:** artista, album o titoli mancano e non si sono trovati. Se metti comunque la spunta, l'album viene incluso e compare nell'elenco **Da completare**.

Il pulsante **CD estratti** aggiunge la cartella in cui il programma estrae i CD. Se cambi la cartella della raccolta, indica qui quella precedente. Checksum e registri dei tuoi CD estratti vengono trasferiti insieme.

Le vecchie cartelle restano come sono finché non attivi **Elimina l'origine dopo la copia**. Ogni copia viene riletta e confrontata con l'originale. Quale file è andato dove si legge nella raccolta, in `PhonoCrate-Protokolle`. Se annulli, gli album finiti restano e una nuova esecuzione continua con il resto.

**Elimina l'origine dopo la copia** ripulisce le vecchie cartelle dopo la copia. La spunta all'inizio è sempre tolta. Il programma confronta ancora una volta la musica di ogni file con la copia tramite checksum, indica numero, dimensione e cartelle e chiede conferma. I file convertiti e tutto ciò che non si può confrontare con sicurezza restano. Sulle unità di rete non elimina mai nulla. Sui dischi rigidi i file vanno nel cestino; sulle chiavette USB sono persi per sempre.

**Brani sciolti:** i file come `Ace of Base - Cool Summer.mp3`, che non appartengono a un album completo, vanno in `Ace of Base/Brani singoli`. Se mancano i tag, il programma prende artista e titolo dal nome del file. Se nei tag c'è un album, cerca il numero di traccia giusto in MusicBrainz e mette il brano nella cartella dell'album. Se lo stesso brano è già nella raccolta, conta come doppione. Restano dubbi solo i brani di cui non si riesce a stabilire artista o titolo.

**Formati:**

| Vecchio file | Nella raccolta |
|---|---|
| FLAC, MP3 | invariato |
| WAV, AIFF, ALAC, APE, WavPack, WMA Lossless | FLAC, verificato bit per bit |
| DSF (DSD) | FLAC a 88,2 kHz e 24 bit |
| M4A, OGG, WMA | invariato, o MP3 se vuoi |
| M4B (audiolibro) | invariato, con i capitoli |
| AAC | M4A senza nuova codifica, o MP3 se vuoi |
| Opus, Musepack | MP3 |

Conservare M4A, OGG e WMA suona meglio, perché ogni ulteriore conversione toglie qualità. Per convertire serve il programma gratuito ffmpeg. Se manca, compare un pulsante per scaricarlo. Il K-Lite Codec Pack non sostituisce ffmpeg: è pensato per la riproduzione. I due convivono senza problemi. I file protetti (M4P) e formati rari come DFF vengono solo contati nell'anteprima.

Nelle copie FLAC complete il programma riconosce il CD dalla durata delle tracce. Se lo inserisci più tardi, sa che lo hai già. Anche **Verifica la copia** funziona con questi album.

## Backup della raccolta

Tiene aggiornata una copia di tutta la raccolta su un altro disco. Lo trovi nella finestra **Raccolta**.

1. Scegli una cartella sull'altro disco. Se contiene già altro, il programma propone la sottocartella `Musik-Sicherung`, così non si mescola nulla.
2. Il programma confronta e mostra che cosa è nuovo, cambiato o sparito.
3. **Esegui il backup ora** trasferisce solo questi file e rilegge ogni copia per controllo.

Non viene eliminato nulla: i file sostituiti e quelli spariti vanno nella cartella `Alte Fassungen` del backup, ordinati per data. Puoi svuotarla a mano quando lo spazio scarseggia. Se rinomini soltanto i file, il programma rinomina anche le copie invece di trasferirle di nuovo.

Un backup interrotto riprende la volta successiva dallo stesso punto. Se la raccolta non è raggiungibile o è vuota, non succede nulla. Se mancano molti più file del normale, il programma avvisa prima del backup.

**Backup automatico:** dopo il primo backup fatto a mano, il programma continua da solo, di norma ogni settimana. In Impostazioni, **Backup**, scegli ogni giorno, ogni settimana, ogni mese, quando colleghi il disco oppure mai, e da che ora.

- Se il disco non c'è al momento previsto, il backup parte appena lo colleghi. Se manca a lungo, il programma te lo ricorda.
- Il programma deve essere aperto. Se vuoi, si avvia ridotto a icona insieme a Windows.
- Avanzamento e risultato compaiono in alto nella finestra principale. Scollega il disco solo quando il backup è finito.
- Se nella raccolta mancano molti più file del normale, si ferma e ti chiede, invece di metterli da parte anche nel backup.
- Mentre viene letto un CD non parte nessun backup.

**Verifica il backup** legge tutto il backup e lo confronta con i checksum in `phonocrate-sicherung.json`. Così si scoprono i danni al disco. Conviene farlo dopo il primo backup e poi una o due volte l'anno.

## Trasferire su un lettore

Porta un lettore con memoria propria, per esempio il Bluesound Vault, allo stato della raccolta. Lo trovi nella finestra **Raccolta**.

- Vengono trasferite solo musica e copertine. Se una traccia esiste in FLAC e MP3, va solo il FLAC, altrimenti ogni album comparirebbe due volte nella libreria.
- La volta successiva vengono trasferiti solo i file nuovi e modificati. Ciò che togli dalla raccolta sparisce anche dal lettore. Vale solo per i file che il programma stesso ha messo lì. Gli altri non li tocca mai.
- Sul lettore il programma non conserva vecchie versioni. Per quelle c'è il backup.

**Come aggiornare il Vault:**

1. Porta la musica del Vault nella raccolta con **Importa vecchia musica**.
2. Crea di nuovo l'anteprima per il Vault. Se ora ogni album è segnato come «doppione» e nessun file risulta illeggibile o non supportato, c'è tutto.
3. Fai il backup della raccolta ed esegui **Verifica il backup**.
4. Per prova, trasferisci in una sottocartella vuota del Vault e ascolta.
5. Solo allora svuota la cartella della musica del Vault in Esplora file di Windows. Il programma non lo fa da solo, di proposito.
6. **Trasferisci sul lettore**, poi avvia «Reindex music collection» nell'app BluOS.

Trovi il Vault in Esplora file, in «Rete», o tramite il suo indirizzo IP, per esempio `\\192.168.1.50`. Se Windows chiede di accedere, entra come ospite (Guest). Secondo il produttore la musica si trova nella cartella `Shared` o `Music`.

## Creare MP3 da FLAC

Seleziona album o brani nella raccolta e fai clic in basso su **Crea MP3**. I file MP3 vengono salvati con tag e copertina accanto ai file FLAC, che restano invariati. La qualità si imposta in **Impostazioni**, **Uscita**. Ciò che esiste già come MP3 viene saltato. I FLAC con risoluzione superiore a quella di un CD richiedono ffmpeg.

## Musica per chiavetta, scheda di memoria, lettore MP3 o telefono

**Su chiavetta o telefono** copia la musica selezionata, il risultato della ricerca, una playlist o tutta la raccolta.

- **Formato:** Come MP3 la riproduce ogni dispositivo. Gli MP3 esistenti vengono copiati, tutto il resto viene convertito. Altrimenti i file vengono copiati così come sono.
- **La volta successiva** il programma copia solo ciò che è nuovo o modificato. Nella destinazione non cancella nulla e non tocca i file che non ha messo lui. Ciò che ha copiato lo annota lì in `phonocrate-export.json`.
- **Android:** Se Windows non mostra una lettera di unità per il telefono, scegli una cartella sul PC e poi trascinala in Esplora file nella cartella «Music» del telefono.
- **iPhone e iPod touch:** Il modo più semplice è l'app gratuita [VLC](https://apps.apple.com/app/vlc-media-player/id650377962). Copia qui la musica in una cartella del PC, attiva in VLC, alla voce Rete, la condivisione via Wi-Fi, apri l'indirizzo mostrato nel browser del PC e trascina i file sulla pagina. Entrambi i dispositivi devono essere nello stesso Wi-Fi e VLC deve restare aperto. La musica si trova poi in VLC, non nell'app di musica di Apple. I passaggi sono anche nella finestra, in **iPhone e iPod touch: ecco come**. Per l'app di musica di Apple, aggiungi la cartella nel programma di Apple sul PC; iTunes non supporta il FLAC.

Espelli la chiavetta o la scheda in Windows prima di rimuoverla. **Trasferisci sul lettore** è un’altra cosa: tiene un dispositivo come il Bluesound Vault allineato a tutta la raccolta.

## Ascolta nel browser

**Ascolta nel browser** nella raccolta mostra i tuoi album su telefono, tablet o iPod, con copertine, ricerca e lettore. Non serve alcuna app. All’inizio è disattivato.

- Attivalo nella finestra e scansiona il codice QR con l’app fotocamera. Ogni codice vale per un dispositivo. Poi salva la pagina tra i preferiti.
- Il PC deve essere acceso con PhonoCrate in esecuzione, ed entrambi devono essere nella stessa rete. Puoi rimuovere i dispositivi collegati in qualsiasi momento. Non possono modificare né eliminare nulla.
- Ciò che il browser non sa riprodurre viene convertito in MP3 durante l’ascolto, quindi il primo brano parte un po’ più tardi. Per formati diversi da FLAC e MP3 serve ffmpeg.

## Riscrivere i tag più tardi

Ogni cartella di album contiene `cd-info.json` con il Disc ID di MusicBrainz, l'ID di FreeDB, l'indice del CD e i checksum. Il Disc ID si trova anche nei tag.

Con **Riscrivi i tag** scegli una cartella di album. Il programma cerca di nuovo, anche con artista o album modificati. **Scrivi i tag** aggiorna poi tag, nomi dei file, cartella e copertina. Il CD non serve. Anche Mp3tag può modificare i file. Se li rinomini lì, però, «Riscrivi i tag» non li trova più.

## Impostazioni

Tutte le impostazioni si trovano nella finestra **Impostazioni**. Vengono salvate in `%APPDATA%\PhonoCrate\einstellungen.json`. Se accanto all'EXE c'è un `einstellungen.json`, vale quello. Un clic sul punto interrogativo accanto a un'impostazione la spiega in breve.

**In Esplora file:** Un clic destro su una cartella o su file musicali mostra il menu **PhonoCrate** con **Riproduci**, **Modifica**, **Aggiungi alla raccolta** e **Crea MP3**. In Windows 11 si trova sotto «Mostra altre opzioni». Si disattiva nelle impostazioni e sparisce con la disinstallazione.

Segnaposto per cartelle e nomi dei file:

| Segnaposto | Significato |
|---|---|
| `{cdnr}` | Numero di traccia completo: 01, 02, o 101, 201 con più CD |
| `{nr}` | Numero di traccia senza numero del CD |
| `{titel}`, `{kuenstler}` | Titolo e artista della traccia |
| `{albumkuenstler}`, `{album}` | Artista e nome dell'album |
| `{jahr}`, `{genre}` | Anno, genere |
| `{komponist}` | Compositore, altrimenti artista dell'album |
| `{sprecher}` | Narratore di un audiolibro, altrimenti vuoto |
| `{cd}`, `{cds}` | Numero del CD, quantità di CD |
| `{cdordner}` | «CD 1» con più CD, altrimenti vuoto |
| `{format}` | FLAC o MP3 |

Una barra separa le cartelle. Per cartelle separate per formato usa per esempio `{format}/{albumkuenstler}/{album} ({jahr})`.

In **Nomi dei file**, **Album con più CD**, scegli se tutti i CD stanno in una cartella o ognuno nella propria. In una cartella `{cdnr}` mette davanti il numero del CD: 101, 102, 201, 202. Con le cartelle «CD 1» e «CD 2» ogni CD comincia da 01. Quando cambi, il programma chiede se adattare gli album esistenti. Gli album con un solo CD mantengono 01, 02. `{nr}` è già compreso in `{cdnr}`. Con il selettore **Numerazione**, in alto nella finestra principale, scegli a mano 01 o 101, anche prima di inserire il CD. Vale finché non lo cambi o chiudi il programma.

I DVD bonus non contano. Se nei dati manca il numero del CD, scrivilo nella finestra principale, in «CD … di …».

## Da dove vengono i dati

- MusicBrainz per i dati dei titoli, Cover Art Archive per le copertine: attivi, gratuiti, senza registrazione. Wikidata solo quando controlli una grafia.
- GnuDB, il successore di freedb: viene consultato quando MusicBrainz non è sicuro. Il servizio richiede un indirizzo e-mail. Scrivilo in Impostazioni, Dati dei titoli, altrimenti viene saltato.
- Discogs: This application uses Discogs' API but is not affiliated with, sponsored or endorsed by Discogs.
- Biblioteca nazionale tedesca (Deutsche Nationalbibliothek): solo quando cerchi i narratori degli audiolibri, senza registrazione. Vengono inviati autore e titolo.
- AcoustID: solo se fai clic su «Riconosci dal suono», con una tua chiave gratuita.
- Database CUETools per confrontare i checksum: attivo, senza registrazione. Viene trasmesso solo l'indice del CD.

Quali dati vengono trasmessi è spiegato nella cartella `Datenschutz` (`it.md`).

## La copia è senza errori?

Dopo la lettura il programma confronta ogni traccia con i checksum di altre persone:

- **Confermata (n copie):** altri hanno letto esattamente gli stessi dati. La copia è senza errori.
- **Salvata, ma incerta:** il resto del CD coincide con altre copie, questa traccia no. Pulisci il CD e inseriscilo di nuovo, verrà riletta solo questa traccia. Fuori dalla modalità in serie il CD non viene espulso da solo.
- **Non confermata:** il database non conosce questa edizione. Non è un segno di errore.

I checksum della tua copia si trovano in `cd-info.json` e nel registro. Gli album già salvati si verificano senza CD: **Riscrivi i tag**, scegli la cartella dell'album, **Verifica la copia**. Funziona solo con file FLAC. Se una traccia è diversa, l'album va nell'elenco **Da completare**. Il programma rilegge inoltre ogni file FLAC finito e lo confronta con ciò che è arrivato dal CD. Mentre legge, il PC non va da solo in sospensione.

AccurateRip non è incluso, perché richiede un'autorizzazione dei gestori.

## Tastiera, sintesi vocale e testo grande

- Tutto si può usare senza mouse. Il tasto Tab passa da un campo all'altro, in elenchi e schede servono le frecce, la barra spaziatrice preme i pulsanti e mette le spunte.
- Campi, elenchi e barre di avanzamento hanno nomi per le utilità di lettura dello schermo come l'Assistente vocale di Windows o NVDA. I messaggi vengono letti appena compaiono.
- PhonoCrate segue i temi a contrasto di Windows e la dimensione del testo impostata in Windows in «Accessibilità». Una nuova dimensione vale dopo il riavvio del programma.

Nessuno lo ha ancora provato con un'utilità di lettura dello schermo. Se ne usi una, raccontaci su GitHub come va.

## Se qualcosa non funziona

Puoi selezionare i testi con il mouse e copiarli con Ctrl+C. In elenchi, pulsanti ed etichette usa il tasto destro. **Copia dati** nella finestra principale mette negli appunti tutto ciò che riguarda il CD inserito.

- La finestra resta vuota o il programma non parte: invia `start.log`, `fehler.log` e, se c'è, `haenger.dmp` da `%APPDATA%\PhonoCrate`. I file restano sul tuo PC finché non li invii.
- Un CD non viene riconosciuto: fai clic su **Leggi CD** e controlla il campo «Unità» in Impostazioni, Unità.
- Due unità si disturbano o sono lente: **Prova le unità** nelle impostazioni, scheda dell’unità, legge prima da ciascuna e poi da tutte insieme, e ti dice che cosa ti conviene. Non viene salvato nulla. Puoi copiare il rapporto.

## Compilarlo da soli

Il codice sorgente è su [GitHub](https://github.com/spoa-app/phonocrate). Con l'SDK di .NET 10:

    dotnet test tests/PhonoCrate.Tests
    dotnet test tests/PhonoCrate.App.Tests
    dotnet publish src/PhonoCrate.App -c Release -r win-x64 -o ausgabe

I test richiedono ffmpeg.

Librerie usate: Avalonia (MIT), Microsoft.Data.Sqlite (MIT), SQLite (pubblico dominio), TagLibSharp (LGPL 2.1), libsndfile (LGPL 2.1, contiene tra l'altro LAME, mpg123 e FLAC).

## Licenza

Copyright © 2026 SPoA.app. Con licenza EUPL, versione 1.2 (`LICENSE.txt`, [versioni in tutte le lingue dell'UE](https://interoperable-europe.ec.europa.eu/collection/eupl/eupl-text-eupl-12)). Le licenze dei componenti usati si trovano nella cartella `Lizenzen`.
