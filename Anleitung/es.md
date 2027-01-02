# PhonoCrate 0.58.0

Guarda CD de audio en Windows 10 y 11 (64 bits) como FLAC, MP3 o ambos, con las etiquetas, carátulas y nombres de archivo que elijas. La pestaña **DVD** guarda DVD.

## Primeros pasos

1. Descarga `PhonoCrate-…-Setup.exe` de la [página de versiones](https://github.com/spoa-app/phonocrate/releases/latest) y ejecútalo. No hacen falta derechos de administrador. Si prefieres no instalar nada, extrae el archivo ZIP y haz doble clic en `PhonoCrate.exe`.
2. Si Windows muestra «Windows protegió su PC», haz clic en **Más información** y luego en **Ejecutar de todas formas**. El aviso aparece porque el programa no está firmado. La suma de verificación (SHA-256) de la página de versiones muestra si la descarga es auténtica.
3. Elige carpetas y formatos en **Ajustes**. De forma predeterminada, FLAC y MP3 van a `PhonoCrate`, dentro de tu carpeta de música.
4. Inserta un CD de audio.

## Instalar, actualizar, eliminar

El instalador coloca PhonoCrate en `%LOCALAPPDATA%\Programs\PhonoCrate` para tu cuenta de Windows, con una entrada en el menú Inicio y, si quieres, en el escritorio. Déjalo ahí: en carpetas como `C:\Program Files`, la actualización integrada no puede sustituir nada.

- **Actualizar a mano:** ejecuta el instalador de la versión nueva. Reconoce la instalación existente y sustituye solo el programa. Si PhonoCrate sigue abierto, ofrece cerrarlo.
- **Si usabas el ZIP:** el instalador encuentra esa copia y ofrece sustituirla. Los accesos directos, el inicio automático y los ajustes se trasladan, los archivos antiguos del programa se eliminan y tus propios archivos de la carpeta se conservan. Si está en `C:\Program Files`, Windows pide una vez derechos de administrador.
- **Eliminar:** en la configuración de Windows, en Aplicaciones. Los ajustes, la colección y la música se conservan.

## Idioma

El programa está disponible en 48 idiomas: los 24 idiomas oficiales de la UE y además romanche, alemán suizo, noruego, ucraniano, turco, árabe, hebreo, japonés, afrikáans, islandés, luxemburgués, catalán, galés, albanés, serbio, macedonio, chino simplificado, coreano, hindi, ruso, persa, vietnamita, indonesio y filipino. En árabe, hebreo y persa las ventanas van de derecha a izquierda. El instalador propone el idioma de Windows y allí puedes elegir otro. Sin el instalador, el programa sigue a Windows; si el idioma no está disponible, usa el inglés. Puedes cambiarlo en Ajustes, Salida, arriba del todo. Después el programa se reinicia.

Si una traducción suena mal, puedes mejorarla: **Abrir archivos de idioma**, junto a la elección del idioma, muestra la carpeta para ello, con una plantilla de todos los textos y una breve explicación. Allí también puedes añadir un idioma nuevo. Este manual existe en español, alemán, inglés, francés, italiano, portugués y maltés; en los demás idiomas se abre el inglés. Lo encuentras en el archivo ZIP y en Ajustes, Ayuda, **Abrir el manual**; el botón lo muestra en el navegador. «Novedades» solo existe en alemán. Los marcadores como `{titel}` y las carpetas «Alte Fassungen» (versiones antiguas) y «PhonoCrate-Protokolle» (registros) se llaman igual en todos los idiomas, para que una colección siga encajando después de cambiar.

## Probar sin CD

En el símbolo del sistema, en la carpeta del programa:

- `PhonoCrate.exe --demo` simula un CD conocido.
- `PhonoCrate.exe --demo-unbekannt` simula un CD desconocido. Escribe por ejemplo «Die Demoband» como artista.

La demostración guarda archivos reales en la carpeta de los CD extraídos y usa datos inventados.

## Qué ocurre al insertar un CD

- **Coincidencia clara:** el programa carga los datos y la carátula, lo guarda todo y expulsa el CD. Entonces puedes insertar el siguiente. Tras la expulsión, el último CD leído sigue a la vista hasta que insertes otro. Así puedes corregirlo enseguida: cambia artista, álbum, número de CD o títulos, o busca en Internet, y después **Escribir etiquetas**. Eso cambia etiquetas, nombres de archivo y carpeta. Mientras haya algo sin guardar, el siguiente CD espera. Para desactivarlo: Ajustes, **Unidad**.
- **Ninguna coincidencia, o ninguna segura:** no se guarda nada. El programa emite un sonido. Escribe el artista y/o el álbum y pulsa Intro. Si se encuentra un álbum que encaja en número y duración de las pistas, el resto es automático. Si no, elige la edición correcta en la lista y haz clic en **Guardar**.
- **Código de barras en vez de nombre:** escribe el número bajo el código de barras en el campo **Código de barras** y pulsa Intro. También sirve un lector de mano que funcione como teclado, aunque el cursor esté en artista o álbum. Se busca en MusicBrainz. No todos los CD tienen allí su código de barras; en ese caso, busca por nombre.
- **Escanear el código de barras:** **Escanear**, junto al campo, abre una ventana con dos opciones. **Cámara web:** pon delante la parte trasera de la caja; la ventana se cierra en cuanto reconoce el número. **Móvil:** escanea el código QR con la app de cámara y, en la página que se abre, haz una foto del código de barras. La ventana sigue abierta para los siguientes CD. No hace falta instalar nada, pero el PC y el móvil deben estar en la misma wifi. Si pregunta el firewall de Windows, permite las redes privadas. Las imágenes solo se analizan en tu PC y no se guardan.
- **Discogs como segunda fuente:** si MusicBrainz no encuentra nada seguro para un código de barras o un nombre, el programa pregunta a Discogs. Necesitas allí una cuenta gratuita y una clave propia: **Ajustes > Datos > Obtener clave**, haz clic en “Generate new token” en Discogs y pégala. No hace falta crear una aplicación. Sin clave o sin la casilla marcada, Discogs queda desactivado. De allí solo vienen datos del álbum, no carátulas. Un enlace sobre la lista de pistas indica cuándo los datos son de Discogs.
- **No aparece en ningún sitio:** escribe los títulos a mano y haz clic en **Guardar**. Si MusicBrainz aún no conoce el CD, aparece **Añadir a MusicBrainz**: se abre el navegador con los datos rellenados, los revisas y los envías allí tú mediante una cuenta gratuita. Por favor, solo CD originales comprados, nada de grabados en casa ni copias, y solo datos de la carátula o del CD. Mira antes si el álbum ya está allí. Si MusicBrainz no responde, la ventana ofrece **Mirar otra vez**. En cuanto cambias algo, desaparece la línea **Edición**. **Mostrar de nuevo los resultados** la recupera, y lo que escribiste figura allí como **Datos propios**. Si falta la carátula, **Buscar carátula** abre Cover Art Archive y Google Imágenes con tus datos. O arrastra una imagen del navegador o del Explorador a la zona de la carátula, también vale **Ctrl+V**. **Recortar** la convierte en un cuadrado sin bordes; en la colección está en la carátula grande y en **Editar**.
- **Errores de lectura:** el CD se queda en la unidad, y la pista afectada queda marcada en la lista de pistas y en el registro. El álbum aparece después en la lista **Por completar**. Si la unidad se atasca cinco minutos en total en una pista, sigue con la siguiente. **Expulsar** también funciona durante la lectura y la cancela.
- **Protección anticopia:** a partir del año 2000 hubo CD con un índice falso a propósito. El programa avisa y no los lee. Si un CD o DVD no se puede leer, se abre una ventana con el motivo y el botón **Expulsar**. No detiene nada ni quita el teclado a otros programas. Se desactiva en los ajustes, en la pestaña de la unidad.
- **Pistas ocultas:** Algunos CD tienen antes de la primera canción música que ningún reproductor muestra. El programa la busca y la guarda como pista 0. No todas las unidades pueden leer esa parte. Si desmarcas la pista, después no cuenta como ausente.
- **CD antiguos con preénfasis:** Algunos CD, sobre todo de los años ochenta, tienen agudos realzados que solo los reproductores de CD vuelven a bajar. El programa lo detecta y lo corrige al guardar. Antes se comparan los datos sin cambios.
- **Videoclips:** algunos CD de música contienen también vídeos. El programa los guarda junto a la música, como original, como MP4 o ambos. Antes puedes cambiar el nombre, y en la colección puedes ver el vídeo. Se elige en los ajustes, en la pestaña de salida. MP4 necesita ffmpeg.

En Ajustes, Unidad, puedes desactivar el guardado automático. Allí también puedes elegir que los CD desconocidos se guarden sin preguntar, para etiquetarlos más tarde.

Al insertar un disco, la ventana principal pasa a la pestaña **CD** o **DVD**, siempre que en la otra no haya nada en marcha ni sin guardar. Esto y los dos últimos puntos también se desactivan en Ajustes, Unidad.

## Muchos CD seguidos: modo en serie

Marca **Modo en serie** arriba en la ventana principal. El programa lee entonces cada CD sin preguntar y lo expulsa, aunque algo no esté claro. Al activarlo, la bandeja se abre si no hay ningún CD en la unidad. Sigue activo hasta que lo desactives.

Los CD dudosos se reúnen en la lista **Por completar**. El botón aparece en cuanto hay algo en ella:

- **Faltan el artista y el título:** la música ya está guardada, de momento en «Artista desconocido». Haz clic en **Completar los datos**, busca el álbum y haz clic en **Escribir etiquetas**. Los archivos y las carpetas reciben entonces los nombres correctos. No necesitas el CD.
- **Pistas dudosas:** limpia el CD e insértalo de nuevo. El programa lo reconoce y vuelve a leer solo esas pistas.

Los álbumes terminados desaparecen solos. La lista también funciona sin el modo en serie y está en `nacharbeiten.json`, junto a los ajustes.

Si el programa no puede escribir, por ejemplo porque el disco está lleno, el CD se queda en la unidad y la serie se detiene.

## Colección

Los artistas están a la izquierda, con sus álbumes al lado; el álbum elegido, con su carátula y sus pistas, a la derecha, o debajo en ventanas estrechas. Si hay varios álbumes marcados, a la derecha aparecen las pistas de todos ellos, un álbum debajo de otro. Los botones de abajo valen para los álbumes marcados o, si marcas pistas a la derecha, solo para ellas. Todo lo que afecta a la colección entera está en **Más acciones**: Importar música antigua, Transferir al reproductor, Comparar duplicados, Completar carátulas, Exportar lista. Encima de la lista eliges el orden: **Por artista**, **Por título del álbum** o **Por año**.

Haz clic en un artista a la izquierda para ver solo sus álbumes, o en **Todos los artistas** para volver a verlos todos. Encima de la lista puedes cambiar a **Compositores**, por ejemplo para la música clásica. El programa lo recuerda para cada categoría. Los álbumes sin ese dato están en **Sin compositor**; indícalo ahí con **Editar**, también para varios álbumes a la vez. Si solo quieres ver los álbumes, elige arriba a la derecha **Álbumes** en lugar de **Artistas y álbumes**. La colección se abrirá así la próxima vez.

La colección es una ventana propia con su sitio en la barra de tareas. Si cierras la ventana principal, la colección sigue abierta y la música continúa. **Mostrar la ventana principal**, entre las demás acciones, la recupera, y también al insertar un CD o DVD. El programa termina cuando las dos ventanas están cerradas. Lo cambias en los ajustes, en la primera pestaña, con **Colección en su propia ventana**. Con **Abrir la colección al iniciar** aparece enseguida. Los **ajustes** se abren aquí con la rueda dentada de arriba a la derecha, igual que en la ventana principal.

El botón **Colección** muestra todos los CD de la carpeta de la colección. La búsqueda también encuentra partes de palabras en título, artista, álbum, género y año. Varias palabras la acotan más, los acentos no importan. También puedes limitar los años y cambiar entre **Álbumes** y **Pistas sueltas**. La lista **Todos los CD** debajo de la búsqueda muestra qué falta y en cuántos CD. Elige una entrada para ver solo esos; con **Seleccionar todo** y **Editar** los cambias de una vez:

- **Sin carátula:** no hay ninguna imagen ni en la carpeta ni en la música.
- **Incompletos:** faltan archivos de música.
- **Duplicados:** el mismo CD o el mismo álbum está más de una vez. Tú decides qué pasa con ellos, mira más abajo.
- **Sin año**, **Sin género:** al álbum le falta ese dato.
- **Sin datos:** todavía faltan el artista y los títulos.
- **Lectura dudosa:** al menos una pista no se pudo leer de forma fiable o difiere de todas las copias conocidas.
- **Con pérdida:** Estos álbumes solo existen en MP3 o en un formato parecido.
- **Calidad baja:** Al menos una pista está tan comprimida que se nota al oírla.

Cada álbum y cada pista muestran su calidad, desde **original confirmado** (otras personas han leído los mismos datos del mismo CD), pasando por **sin pérdida**, **muy buena** y **buena**, hasta **baja**, junto con el formato y la tasa de bits. Pasa el ratón por un álbum para verla en cada pista. El programa lee para ello los datos técnicos del archivo: no puede saber si un archivo FLAC fue antes un MP3. Solo el original confirmado tiene un origen seguro.

La ventana puede quedar abierta durante la extracción. Solo muestra los CD que este programa ha guardado o importado, porque los reconoce por su `cd-info.json`.

Todo está en una base de datos SQLite, `sammlung.db`, junto a los ajustes. Puedes elegir otra carpeta en el instalador o en Ajustes, Salida; una base de datos existente se traslada también. Usa un disco de este PC, no una unidad de red: si se corta la conexión, la base de datos puede dañarse. Puedes abrirla con programas como DB Browser for SQLite, pero no la modifiques: lo que cuenta son los archivos `cd-info.json` de las carpetas de los álbumes. Si borras la base de datos, el programa la reconstruye en el siguiente inicio.

Si no se puede acceder a la carpeta de la colección, por ejemplo porque el NAS está apagado, la colección muestra el último estado conocido.

**Exportar lista** guarda toda la colección o el resultado de la búsqueda como PDF para imprimir y enviar, o como tabla (CSV) para Excel. Eliges si contiene solo los álbumes o también todas las pistas, y si se indica la calidad. Las carpetas solo aparecen si marcas la casilla: revelan dónde está tu música, así que déjalas fuera si vas a pasar la lista a otros.

**Buscar carátula:** si falta la carátula, junto al álbum elegido aparecen **Buscar carátula** y **Elegir imagen del PC**. La búsqueda muestra carátulas de Internet para el artista y el álbum, también de distintas ediciones. Si no encuentra nada, acorta el título. La imagen elegida se guarda en la carpeta y en los archivos de música, todo lo demás queda como está. Si ninguna encaja, **Buscar imágenes en Google** abre tu navegador con el artista y el álbum. Haz allí clic derecho en la imagen, elige «Copiar imagen» y haz clic en **Pegar imagen** en el programa o pulsa Ctrl+V. También puedes arrastrar a la ventana la imagen desde el navegador o un archivo de imagen. Las imágenes de la red pueden estar protegidas por derechos de autor.

**Unificar grafías:** si un artista, álbum o título aparece en la colección con distintas grafías, como «AC-DC» y «ACDC», el botón **Grafías** sobre la lista muestra el número de propuestas. Ahí ves las grafías con la carátula y el número de álbumes. Un clic fija la correcta, o escribes otra, por ejemplo «AC/DC». En caso de duda vale lo que pone en la portada. **Consultar en internet** pregunta a MusicBrainz y Wikidata. Después el programa unifica todos los álbumes en segundo plano, y la grafía vale también para los CD nuevos y la música incorporada. En **Fijadas** la cambias o la eliminas y deshaces los cambios. Cada cuánto busca el programa nuevas diferencias se ajusta en Ajustes, Datos, en **Comprobar grafías**, también «Nunca». Por su cuenta solo cambia lo que has fijado. Los archivos y carpetas conservan su nombre, salvo que marques **Renombrar archivos y carpetas según el patrón**. También se comprueban las erratas, como «Alanis Morrisette», y el compositor. En la ventana principal y al editar, el programa ya pregunta debajo del campo del artista, por ejemplo: ¿Querías decir «Alanis Morissette»? Para ello envía el nombre a MusicBrainz, si está activado. Solo cambia algo si lo aceptas. Si cambias el artista del álbum, las pistas con el mismo nombre cambian también.

**Recopilatorios:** según la fuente, los álbumes de varios artistas figuran como «Various», «VA», «Diverse» o algo parecido. Al extraer, importar y editar, el programa lo convierte siempre en «Various Artists», en las etiquetas, en el nombre de la carpeta y en la colección. Los artistas de cada pista se mantienen. En Ajustes, Datos de los títulos, puedes desactivar **Un solo nombre para recopilatorios** o escribir otro nombre. El programa no cambia por sí solo los álbumes que ya están en la colección, los propone en **Grafías**.

**Carpeta:** junto al álbum elegido aparece la carpeta donde están los archivos. Un clic la abre.

**Los álbumes de varios CD** aparecen en la lista como un solo álbum, con los CD separados a la derecha. Si los archivos tienen otros nombres que los del ajuste, un botón junto al álbum los cambia, tras una vista previa. Para toda la colección usa **Unificar numeración** en **Más acciones**. El cambio se hace en segundo plano y puedes seguir escuchando música y leyendo CD. Puedes cancelarlo: los álbumes terminados quedan así, los demás no cambian. Si la unidad desaparece a medias, el programa restaura el álbum empezado en el próximo inicio. Las listas de reproducción se actualizan.

**CD divididos:** si las pistas de un CD están en la colección como dos álbumes, por ejemplo 1 a 14 y 15 a 17, **Unir** los convierte de nuevo en uno. Si los CD de un álbum tienen títulos algo distintos, **Unificar títulos de álbum** los iguala.

**Carátula grande:** un clic en la carátula la muestra en grande, con un enlace para buscar el álbum en internet. En las pistas sueltas, **Buscar carátula** vale para una canción.

**Completar carátulas:** la carátula se guarda en cada carpeta de álbum como `cover.jpg` y `folder.jpg`, porque los reproductores buscan nombres distintos. El botón añade los archivos que faltan a los álbumes antiguos y no cambia los que ya existen. Los nombres se eligen en Ajustes, Carátula. Si una imagen descargada supera los 600 KB, el programa toma por sí mismo la versión más pequeña.

**CD duplicados:** si insertas un CD que ya está guardado por completo, oyes un sonido de aviso y el programa indica dónde está. No se vuelve a leer. Si aun así quieres leerlo de nuevo, pon «Si el archivo ya existe» en «Sobrescribir» en los ajustes.

## Comparar duplicados

**Comparar duplicados** en la ventana **Colección** muestra lado a lado los CD, álbumes y canciones que están varias veces, con carpeta, tamaño, formato y calidad. Si hay una diferencia clara, aparece una recomendación. No hay nada seleccionado: tú decides para cada versión si se queda, se mueve o se elimina. Siempre queda una versión en la colección, y el programa comprueba antes que de verdad está ahí.

- **Mover:** la versión va a una carpeta que elijas fuera de la colección.
- **Eliminar:** los archivos van a la papelera. En memorias USB se pierden para siempre. En unidades de red pueden perderse para siempre, salvo que el NAS tenga su propia papelera.

**Versiones:** si un álbum está guardado varias veces, **Comparar versiones** a su lado abre solo sus versiones. **Aceptar la recomendación** conserva la versión recomendada y marca las demás para ordenar: van a la papelera, o se mueven donde no la hay. Solo **Ordenar** lo lleva a cabo, tras preguntarte. Debajo están las pistas de las versiones una al lado de otra, tal como están de verdad en las carpetas, con duración y calidad. Las diferencias y las pistas que faltan van en negrita. En la lista de todos los duplicados las muestra **Comparar pistas**. Lo que mejor encaja aparece en verde claro y con una marca.

Una canción que está en un álbum y en un recopilatorio no cuenta como duplicada. Si quieres ver también esas canciones, marca **Mostrar también canciones que están en varios álbumes, por ejemplo en un recopilatorio**. Si eliminas una, ese álbum deja de estar completo; el programa lo avisa. Lo que se ha hecho queda anotado en `PhonoCrate-Protokolle`.

## Música clásica, bandas sonoras y audiolibros

El programa reparte los álbumes en las áreas **Música**, **Clásica**, **Bandas sonoras**, **Audiolibros**, **Sonidos de la naturaleza** y **Sonidos y efectos**. Se guía por el género, en los CD también por MusicBrainz, y cuenta los archivos M4B como audiolibros. Todo sigue en una sola colección, donde puedes mostrar un área sola. Si el programa se equivoca, cambia el **Área** en la ventana principal o en **Editar**, también para varios álbumes a la vez. Si eliges tú el área, el programa también rellena el género correspondiente, por ejemplo «Audiolibro». Se pone en primer lugar, los géneros existentes quedan detrás, separados por punto y coma, y los valores sin sentido como «misc» desaparecen. Si vuelves a cambiar de área, se quita de nuevo. En Ajustes, **Áreas**, decides para cada área qué género es y si se rellena. Si el programa detecta el área por sí mismo y el género de la fuente no encaja, el adecuado se pone delante: en una banda sonora, «Classical» pasa a ser «Bandas sonoras; Classical».

**Géneros como etiquetas:** En la ventana principal y en **Editar**, cada género aparece como una etiqueta. Escribe uno y pulsa Intro para añadirlo, la ✕ lo quita, y debajo están los géneros más frecuentes de tu colección para hacer clic. El primero es el género principal y va en color; un clic en otro lo pone delante. En la colección, un clic en un género junto a la carátula muestra todos sus álbumes.

**Áreas propias:** en Ajustes, **Áreas**, creas las tuyas, por ejemplo para canciones infantiles. Puedes cambiar el nombre, ordenar y desactivar todas menos Música, y quitar las tuyas. Con las **Palabras clave** el programa clasifica solo: cuentan en el género y como palabras completas en el título del álbum. Un género conocido va antes que el título, así que una banda sonora de «Star Trek» sigue en Bandas sonoras. Lo que fijas a mano se mantiene siempre. Si quitas un área, el programa pregunta a qué otra van sus álbumes. Los archivos se quedan donde están.

**Carpetas propias:** de fábrica todas las áreas comparten las mismas carpetas. En Ajustes, **Áreas**, das a cada área la suya, por ejemplo `Clásica/{komponist}/{album}`. Está dentro de la colección. Vale para los álbumes nuevos. Los existentes se mueven cuando los seleccionas y los guardas en **Editar**; antes ves una vista previa.

**Los audiolibros** se importan como la música antigua. Los archivos M4B quedan sin cambios y conservan sus capítulos. Si faltan números de pista, vale el orden de los nombres de archivo. Las listas de reproducción por reglas solo incluyen audiolibros si indicas su género. En el campo **Leído por** están los narradores, varios separados por comas. Solo aparece en los audiolibros, en la ventana principal, en **Editar** y en la colección, y la búsqueda los encuentra. El artista sigue siendo el autor. Se guarda en un campo propio del archivo (`NARRATOR`) y, si está libre, en el campo compositor, porque algunos reproductores de audiolibros solo miran allí. Si falta el narrador en álbumes de la colección, ayuda **Buscar narradores**, junto al álbum o en **Más acciones** para todos. Elige una sugerencia de internet o lee el nombre en la carátula grande. No se guarda nada antes de la vista previa.

## Editar etiquetas y carátulas

Selecciona un álbum en la **Colección**, o varios con Ctrl y Mayús, y haz clic en **Editar**. También funciona con pistas concretas si cambias arriba a **Pistas sueltas**.

**Reconocer por el sonido:** Si faltan los títulos o no son correctos, haz clic en **Reconocer por el sonido** en la ventana **Editar**. El programa escucha los dos primeros minutos de cada título y pregunta al servicio AcoustID. Ves todas las propuestas, las seguras ya están marcadas, y eliges qué se aplica. Si varios títulos aparecen juntos en un álbum, también propone el álbum. Como siempre, se guarda solo después de la vista previa. AcoustID exige a cada usuario una clave propia gratuita, y el programa la pide la primera vez. El servicio no suele conocer la música grabada por ti.

**Deshacer:** Después de un cambio aparece abajo el botón **Deshacer**. Restaura etiquetas, nombres de archivo, carpetas y portadas de todos los álbumes de ese cambio, aunque fueran muchos. Funciona con el último cambio y mientras el programa esté abierto.

**Sin pasar por la colección:** arrastra una carpeta de álbum o sus archivos desde el Explorador a la ventana principal o a la colección. También funciona con álbumes que aún están en la carpeta de los CD copiados. La carpeta necesita el archivo `cd-info.json`. Si la carpeta está en otro sitio, por ejemplo en una memoria USB, solo cambian las etiquetas y los nombres de archivo, y la carpeta conserva su nombre.

- **Campos comunes:** artista, álbum, año y género valen para todos los álbumes seleccionados. Donde difieren, el campo muestra «‹conservar›» y cada álbum mantiene su valor. «‹vaciar›» elimina el año o el género. La lista desplegable contiene los valores que ya se usan.
- **Pistas:** en la lista cambias números, títulos y artistas uno por uno. **Rellenar** pone un artista a todas las pistas de la lista. Si cambias el artista del álbum, las pistas del mismo artista cambian también, los invitados se quedan.
- **Unir varios CD:** selecciónalos, ponles a todos el mismo nombre de álbum y marca **Numerar los CD en este orden**. Cuenta el orden de la lista.
- **Carátula:** una imagen elegida sustituye la carátula de todos los álbumes seleccionados. Para un solo álbum, el programa puede buscar en Internet.
- **Cambiar nombres:** los archivos y las carpetas reciben nombres según tu patrón. Sin la marca, solo cambian las etiquetas. Si tienes el mismo CD dos veces, el segundo recibe su propia carpeta, terminada en «(2)».

**Vista previa** muestra cada cambio con el valor antiguo y el nuevo, y los nombres de archivo antiguos y nuevos. Solo **Guardar** los escribe. Después hay una tabla con los cambios en la colección, en `PhonoCrate-Protokolle`.

El álbum, el año, el género, el compositor, el área y la carátula valen siempre para un álbum entero, no para pistas sueltas. El programa no toca otras etiquetas, como el comentario. Para eso está Mp3tag.

## Escuchar música

En la **Colección**, marca álbumes o pistas y haz clic en **Reproducir**. También vale un doble clic. Un doble clic en una pista reproduce el álbum desde ahí, y la pista actual queda marcada. La barra de abajo muestra lo que suena, con pausa, siguiente, aleatorio, repetir y volumen.

- **Cola de reproducción:** la abre el botón con las líneas de la barra. Arrastra a ella álbumes o pistas con el ratón y cambia allí el orden, o usa los botones y la tecla Alt con las flechas.
- **Fundido:** ajusta hasta 12 segundos en la cola. Desactivado, las pistas se siguen sin pausa, lo adecuado para discos en directo y música clásica.
- **Visualización de la música:** encima de la barra, en la colección, como dos agujas de pletina, como barras por tonos o como forma de onda. Verde es normal, naranja fuerte, rojo cerca del límite. Un clic en el título la contrae.
- **Ecualizador:** también encima de la barra, al principio contraído y desactivado. Diez controles de 31 Hz a 16 kHz, plantillas como **Realzar graves** o **Clásica** y las tuyas. Un doble clic pone un control a cero. Con **Según el área** la plantilla cambia sola, por ejemplo para audiolibros. Solo cambia lo que oyes, nunca los archivos, y baja el volumen para que nada se sature. En el ecualizador eliges 5, 10, 15 o 31 bandas y, si quieres, introduces las tuyas en **Frecuencias**.
- **Al lado en vez de abajo:** En Ajustes, **Vista**, colocas el indicador y el ecualizador a la izquierda o a la derecha, cada uno por separado. Si la ventana es demasiado estrecha, quedan abajo.
- **Ganar espacio:** Un clic en el encabezado pliega intérpretes, álbumes, portada o pistas en una tira estrecha, el siguiente los recupera. **Compacto** deja solo álbumes y pistas, **Mostrar todo** lo recupera todo.
- **Ver menos:** En los ajustes, en **Vista**, desmarca todo lo que no necesites en las ventanas o haz clic en **Solo lo imprescindible**. Las funciones se quedan, solo desaparece lo que se muestra. Los avisos y errores los ves siempre.
- **Qué suena después:** en la colección y en la cola, la pista actual aparece en verde con un ▶. La siguiente es amarillo claro (+1), la de después amarillo más oscuro (+2) y la tercera naranja claro (+3). El Auto-DJ también fija las tres siguientes de antemano en cuanto conoce su tempo. Si mueves algo, el orden cambia enseguida.
- **Auto-DJ:** se activa con el botón de los auriculares de la barra. Elige de la cola la pista cuyo tempo encaja mejor, ajusta el tempo hasta un 8 % sin cambiar el tono y mezcla las dos al compás. Después, la pista vuelve a su propio tempo. Lo que mueves tú se queda en su sitio. Si ningún tempo encaja o no hay un ritmo claro, hace un fundido normal. La primera vez calcula el tempo en segundo plano, unos segundos por pista. No cambia tus archivos de música, solo el orden de la cola.
- **Dos platos:** el botón con los dos discos en la barra los abre, para mezclar tú mismo. Arrastra canciones de la colección o de la cola al plato A y al plato B. Al cargar una canción por primera vez, el programa calcula tempo, compás y forma de onda. Arriba corren las dos formas de onda, una sobre otra: azul es el bajo, gris el resto, las líneas completas marcan el inicio de cada compás y las rayas cortas los demás golpes. **A compás** toma el tempo y el compás del otro plato, el tono no cambia. A mano cambias el tempo hasta un 16 %, un doble clic en el control lo restablece. Con el control de fundido pasas de un plato a otro, **Pasar al otro** lo hace en 8 segundos. Los platos y el reproductor normal nunca suenan a la vez. Si cierras la ventana, la música se detiene. No hay preescucha con auriculares.
- **Sin modo DJ:** si no quieres ver ni Auto-DJ ni platos, quita la marca de **Mostrar el modo DJ** en los ajustes, en **Vista**.
- **Mismo volumen para todas las pistas:** el programa mide cada pista la primera vez que la escuchas y guarda el resultado junto a los ajustes. No cambia los archivos de música. Un álbum reproducido en orden conserva sus pasajes suaves y fuertes.
- **Formatos:** el programa reproduce por sí mismo FLAC, MP3, OGG, Opus, WAV y AIFF. Para M4A, M4B, WMA y otros necesita ffmpeg.

Si la unidad de red se corta un momento, la pista actual casi siempre sigue sonando, porque ya está en la memoria.

## Listas de reproducción

En la ventana **Colección**, **Listas de reproducción** abre tus listas. Hay dos tipos:

- **A mano:** marca álbumes o pistas y haz clic en **Añadir a una lista**. Cambia el orden con **Subir** y **Bajar**.
- **Llenar según reglas:** indica género, años o palabras, por ejemplo rock de 1980 a 1989. La lista contiene entonces todas las pistas que coinciden e incluye las nuevas por sí sola.

Cada lista es un archivo M3U8 en la carpeta `Playlists` de la colección. VLC y otros reproductores lo abren. **Reproducir** la reproduce en PhonoCrate y **Abrir en otro reproductor** la abre en el programa predeterminado de Windows. Si cambias el nombre de las pistas o las sustituyes por una versión mejor, el programa actualiza las listas.

**Transferir al reproductor** lleva las listas y las guarda en el reproductor como `.m3u`, porque Bluesound solo menciona esa extensión. Haz después que el reproductor vuelva a indexar. Aún no se ha probado en un Bluesound Vault.

## Extraer en A, coleccionar en B

En Ajustes, Salida, hay dos carpetas: **Guardar los CD extraídos en** y **Carpeta de la colección**. Si la segunda está vacía, es la misma carpeta. Así puedes extraer rápido al disco local y tener la colección en el NAS.

Si las carpetas son distintas, en la ventana **Colección** aparece un botón para **añadir los CD extraídos** en cuanto hay algo pendiente. Muestra una vista previa y copia los CD a la colección con comprobación, sumas de verificación y registro. Los archivos locales se quedan hasta que los borres. El programa avisa en ambos casos de los CD que ya tienes. Ninguna de las carpetas puede estar dentro de la otra.

«Hacer copia de seguridad» y «Transferir al reproductor» parten siempre de la colección.

## Guardar DVD

La pestaña **DVD** convierte las películas en DVD en archivos MP4 y los DVD de datos en archivos ISO. Al insertar un DVD, el programa cambia a esa pestaña y empieza si «Los DVD nuevos se guardan enseguida» está activado. La carpeta de destino, los formatos y la calidad están allí en **Ajustes**.

- El programa detecta los DVD protegidos contra copia y avisa. No los guarda, tampoco como ISO o carpeta, porque tendría que eludir la protección.
- Antes de guardar eliges con las casillas qué títulos se convierten en MP4 o MKV y, si quieres, les das nombres de archivo propios. Los títulos cortos están desmarcados al principio. El ISO y la carpeta contienen siempre el DVD completo. El guardado automático usa la selección inicial.
- **Leer DVD** vuelve a empezar con el DVD insertado, **Expulsar** abre la bandeja.
- Si la unidad no responde al leer, puedes **Cancelar** o **Expulsar** en cualquier momento. Si no llega nada del disco durante 60 segundos, el programa se detiene solo y dice el motivo. El tiempo se cambia en los ajustes de DVD, en la parte avanzada.
- Si la carpeta ya existe o el DVD ya está guardado, decide el ajuste. Con **Preguntar**, el programa espera tu respuesta. A los ajustes de DVD también llegas con la rueda dentada.
- Mientras se lee un CD o el modo en serie está activo, la detección de DVD se detiene. Al revés, los CD esperan mientras se guarda un DVD.
- Para MP4 hay dos extras, y ambos se pueden desactivar en los ajustes de DVD. **Movimiento fluido** convierte conciertos y grabaciones de televisión a 50 imágenes por segundo en lugar de 25, las películas de cine se quedan como están. **Conservar también el sonido original** añade junto a la pista estéreo el sonido del DVD sin pérdida, también envolvente. Esta segunda pista la eliges en el reproductor.
- Para MP4 hace falta ffmpeg, ver más abajo.

## Versiones

En Ajustes, **Versiones**, ves si hay una versión nueva y qué cambia. El botón de actualización la descarga de GitHub, comprueba la suma de verificación y sustituye `PhonoCrate.exe`. Los ajustes y la colección se conservan. El programa lo comprueba al iniciar y después cada seis horas. Mientras haya una versión nueva, la rueda dentada y la pestaña **Versiones** aparecen en color. El programa no instala nada por sí mismo. El programa solo se ejecuta una vez: un segundo inicio trae la ventana abierta al frente. Tras una actualización aparece **Reiniciar ahora** arriba en la ventana principal. Si todavía hay algo en marcha, el programa espera a que termine.

Si una versión nueva no arranca, la anterior está al lado como `PhonoCrate.alt.exe`.

## Antes «CD-Ripper»

Hasta la versión 0.12.0, el programa se llamaba CD-Ripper. Si el archivo del programa todavía se llama `CD-Ripper.exe`, pasa a ser `PhonoCrate.exe` en el siguiente inicio. El inicio automático y los accesos directos del escritorio, del menú Inicio y de la barra de tareas se adaptan. Vuelve a crear los accesos directos que estén en otros sitios.

Desde la versión 0.15.0, las carpetas también se llaman PhonoCrate. En el primer inicio se cambia el nombre de `%APPDATA%\CdRipper` y `%LOCALAPPDATA%\CdRipper`, y los ajustes se conservan. Una carpeta `CD-Ripper` en tu carpeta de música se queda y se sigue usando. Si alguna está en uso, se queda y el siguiente inicio lo intenta de nuevo. En la colección, `CD-Ripper-Protokolle` pasa a ser `PhonoCrate-Protokolle`. Las copias de seguridad conservan su archivo `cd-ripper-sicherung.json`. Todas las demás carpetas que elegiste se quedan como están.

## ffmpeg

El programa gratuito ffmpeg convierte formatos de música antiguos y películas en DVD. No hace falta para extraer CD. No forma parte del paquete:

- Si ya hay un ffmpeg adecuado en el PC, el programa lo encuentra y lo usa. Busca junto a `PhonoCrate.exe`, en la ruta de búsqueda de Windows, en winget, Chocolatey y Scoop y en las carpetas de programas. Las versiones reducidas sin los formatos necesarios se ignoran.
- Si no, un clic lo descarga (39 MB, algo más de 100 MB una vez extraído): donde falte, o en Ajustes, **Versiones**. La fuente es el paquete [imageio-ffmpeg](https://pypi.org/project/imageio-ffmpeg/) con la versión para Windows de [gyan.dev](https://www.gyan.dev/ffmpeg/builds/). Se comprueban la suma de verificación y el arranque antes de sustituir una versión anterior. Después está en `%LOCALAPPDATA%\PhonoCrate\ffmpeg`.
- En **Versiones** ves su versión, su ubicación y si hay una versión más reciente del ffmpeg descargado. El programa no cambia un ffmpeg instalado en otro sitio.

## Importar música antigua

Lleva a tu colección la música de carpetas antiguas, por ejemplo de un Bluesound Vault o de un disco de copias.

1. Abre la **Colección** y haz clic en **Más acciones**, **Importar música antigua**.
2. Indica como destino la carpeta de la colección nueva, por ejemplo `\\NAS\Música\Colección`. No puede ser la misma que una carpeta antigua. El programa la recuerda.
3. Añade una o varias carpetas antiguas, también rutas de red, y haz clic en **Crear vista previa**. Este paso solo lee.
4. Repasa la vista previa. La marca decide qué se incluye. Pasa el ratón por encima de un álbum para ver los nombres de archivo antiguos y nuevos.
5. Haz clic en **Copiar**.

Qué significa la vista previa:

- **Listo:** están todos los datos. El álbum se copia, se renombra y se etiqueta. Si falta algo, el programa lo busca en Internet. Los datos existentes se conservan.
- **Duplicado:** el álbum ya está en la colección, o en mejor versión en una de las carpetas antiguas. FLAC va antes que MP3, completo antes que incompleto. No se copia ni se borra. Si MP3 está activado en los ajustes, las versiones MP3 existentes se incluyen además de FLAC.
- **Versión mejor:** El álbum ya existe, pero aquí suena mejor. La vista previa muestra la calidad de ambas versiones y una recomendación, y la casilla está marcada. Al copiar solo se sustituyen las pistas mejores; las etiquetas, los nombres de archivo y la carátula de la colección se conservan. Los archivos anteriores van a la carpeta `PhonoCrate-Ersetzt` de la colección, ordenados por fecha. Puedes vaciarla a mano.
- **Por aclarar:** faltan el artista, el álbum o los títulos y no se encontraron. Si lo marcas de todos modos, el álbum se incluye y aparece en la lista **Por completar**.

El botón **CD extraídos** añade la carpeta en la que extrae el programa. Si cambias la carpeta de la colección, indica aquí la anterior. Las sumas de verificación y los registros de tus CD extraídos se trasladan también.

Las carpetas antiguas se quedan como están mientras no actives **Eliminar el origen después de copiar**. Cada copia se vuelve a leer y se compara con el original. Qué ha ido a dónde queda anotado en la colección, en `PhonoCrate-Protokolle`. Si cancelas, los álbumes terminados se conservan, y una nueva pasada sigue con el resto.

**Eliminar el origen después de copiar** limpia las carpetas antiguas después de copiar. La casilla siempre está desmarcada al principio. El programa compara otra vez la música de cada archivo con la copia mediante la suma de verificación, indica el número, el tamaño y las carpetas, y pregunta. Los archivos convertidos y todo lo que no se puede comparar con seguridad se quedan. Nunca elimina nada en unidades de red. En los discos duros los archivos van a la papelera; en las memorias USB se pierden para siempre.

**Canciones sueltas:** los archivos como `Ace of Base - Cool Summer.mp3` que no pertenecen a un álbum completo van a `Ace of Base/Pistas sueltas`. Si faltan las etiquetas, el programa toma el artista y el título del nombre del archivo. Si las etiquetas indican un álbum, busca el número de pista correcto en MusicBrainz y coloca la canción en la carpeta del álbum. Si la misma canción ya está en la colección, cuenta como duplicada. Solo quedan por aclarar las canciones cuyo artista o título no se puede determinar.

**Formatos:**

| Archivo antiguo | En la colección |
|---|---|
| FLAC, MP3 | sin cambios |
| WAV, AIFF, ALAC, APE, WavPack, WMA Lossless | FLAC, comprobado bit a bit |
| DSF (DSD) | FLAC con 88,2 kHz y 24 bits |
| M4A, OGG, WMA | sin cambios, o MP3 si quieres |
| M4B (audiolibro) | sin cambios, con capítulos |
| AAC | M4A sin recodificar, o MP3 si quieres |
| Opus, Musepack | MP3 |

Conservar M4A, OGG y WMA suena mejor, porque cada conversión adicional resta calidad. La conversión la hace el programa gratuito ffmpeg. Si falta, aparece un botón de descarga. El K-Lite Codec Pack no sustituye a ffmpeg: está pensado para reproducir. Ambos funcionan a la vez. Los archivos protegidos (M4P) y formatos raros como DFF solo se cuentan en la vista previa.

En las copias FLAC completas, el programa reconoce el CD por la duración de las pistas. Si lo insertas más tarde, sabe que ya lo tienes. **Verificar copia** también funciona con estos álbumes.

## Copia de seguridad de la colección

Mantiene al día una copia de toda la colección en otro disco. La encuentras en la ventana **Colección**.

1. Elige una carpeta en el otro disco. Si ya contiene otra cosa, el programa propone la subcarpeta `Musik-Sicherung`, para que no se mezcle nada.
2. El programa compara y muestra qué es nuevo, qué ha cambiado y qué ha desaparecido.
3. **Guardar copia ahora** transfiere solo esos archivos y vuelve a leer cada copia para comprobarla.

No se borra nada: los archivos sustituidos y los desaparecidos van a la carpeta `Alte Fassungen` de la copia, ordenados por fecha. Puedes vaciarla a mano cuando falte espacio. Si solo cambias nombres de archivos, el programa también los cambia en las copias en vez de transferirlas otra vez.

Una copia cancelada continúa en el mismo punto la próxima vez. Si no se puede acceder a la colección o está vacía, no pasa nada. Si faltan llamativamente muchos archivos, el programa avisa antes de copiar.

**Copia automática:** cuando hayas hecho una copia a mano, el programa se encarga solo, cada semana de forma predeterminada. En Ajustes, **Seguridad**, eliges cada día, cada semana, cada mes, al conectar el disco o nunca, y a partir de qué hora.

- Si el disco no está cuando toca, la copia se hace en cuanto lo conectas. Si falta mucho tiempo, el programa te lo recuerda.
- El programa tiene que estar abierto. Si quieres, se inicia minimizado con Windows.
- El progreso y el resultado aparecen arriba en la ventana principal. No desconectes el disco hasta que la copia haya terminado.
- Si en la colección faltan llamativamente muchos archivos, se detiene y te pregunta, en lugar de apartarlos también en la copia.
- No empieza ninguna copia mientras se lee un CD.

**Verificar copia de seguridad** lee toda la copia y la compara con las sumas de verificación de `phonocrate-sicherung.json`. Así se descubren daños en el disco. Merece la pena después de la primera copia y luego una o dos veces al año.

## Transferir a un reproductor

Pone al día un reproductor con memoria propia, por ejemplo el Bluesound Vault, según la colección. Lo encuentras en la ventana **Colección**.

- Solo se transfieren la música y las carátulas. Si una pista existe en FLAC y MP3, solo va el FLAC, si no cada álbum aparecería dos veces en la biblioteca.
- La próxima vez solo se transfieren los archivos nuevos y modificados. Lo que quitas de la colección desaparece también del reproductor. Esto solo afecta a los archivos que el propio programa puso allí. Los demás no los toca nunca.
- El programa no guarda versiones antiguas en el reproductor. Para eso está la copia de seguridad.

**Cómo poner al día el Vault:**

1. Lleva la música del Vault a la colección con **Importar música antigua**.
2. Crea de nuevo la vista previa del Vault. Si ahora todos los álbumes dicen «duplicado» y ningún archivo aparece como ilegible o no compatible, todo está incluido.
3. Haz una copia de seguridad de la colección y ejecuta **Verificar copia de seguridad**.
4. Para probar, transfiere a una subcarpeta vacía del Vault y escúchala.
5. Solo entonces vacía la carpeta de música del Vault en el Explorador de Windows. El programa no lo hace por sí mismo a propósito.
6. **Transferir al reproductor** y después inicia «Reindex music collection» en la aplicación BluOS.

Encuentras el Vault en el Explorador en «Red» o por su dirección IP, por ejemplo `\\192.168.1.50`. Si Windows pide iniciar sesión, entra como invitado (Guest). Según el fabricante, la música está en la carpeta `Shared` o `Music`.

## Crear MP3 a partir de FLAC

Marca álbumes o pistas en la colección y haz clic abajo en **Crear MP3**. Los archivos MP3 se guardan con etiquetas y carátula junto a los FLAC, que no cambian. La calidad se ajusta en **Ajustes**, **Salida**. Lo que ya existe como MP3 se omite. Los FLAC con más resolución que un CD necesitan ffmpeg.

## Música para memoria USB, tarjeta, reproductor MP3 o móvil

**A memoria USB o móvil** copia la música marcada, el resultado de la búsqueda, una lista de reproducción o toda la colección.

- **Formato:** Como MP3 funciona en cualquier aparato. Los MP3 existentes se copian, todo lo demás se convierte. Si no, los archivos se copian tal como están.
- **La próxima vez** el programa solo copia lo nuevo o modificado. En el destino no borra nada y no toca los archivos que no son suyos. Lo que ha copiado lo anota allí en `phonocrate-export.json`.
- **Android:** Si Windows no muestra una letra de unidad para el móvil, elige una carpeta del PC y arrástrala después en el Explorador a la carpeta «Music» del móvil.
- **iPhone y iPod touch:** Lo más fácil es la app gratuita [VLC](https://apps.apple.com/app/vlc-media-player/id650377962). Copia aquí la música en una carpeta del PC, activa en VLC, en Red, compartir por wifi, abre en el navegador del PC la dirección que muestra y arrastra los archivos a la página. Los dos aparatos deben estar en la misma wifi y VLC debe seguir abierto. La música queda en VLC, no en la app de música de Apple. Los pasos están también en la ventana, en **iPhone y iPod touch: así se hace**. Para la app de música de Apple, añade la carpeta en el programa de Apple del PC; iTunes no admite FLAC.

Expulsa la memoria o la tarjeta en Windows antes de quitarla. **Transferir al reproductor** es otra cosa: mantiene un aparato como el Bluesound Vault al día con toda la colección.

## Escuchar en el navegador

**Escuchar en el navegador** en la colección muestra tus álbumes en el móvil, la tableta o el iPod, con portadas, búsqueda y reproductor. No necesitas ninguna app. De fábrica está desactivado.

- Actívalo en la ventana y escanea el código QR con la app de cámara. Cada código sirve para un dispositivo. Después guarda la página como marcador.
- El PC debe estar encendido con PhonoCrate en marcha, y ambos en la misma red. Puedes quitar los dispositivos conectados en cualquier momento. No pueden cambiar ni borrar nada.
- Lo que el navegador no puede reproducir se convierte a MP3 al escucharlo, así que la primera pista empieza un poco más tarde. Para formatos distintos de FLAC y MP3 hace falta ffmpeg.

## Reetiquetar más tarde

Cada carpeta de álbum contiene `cd-info.json` con el identificador de disco de MusicBrainz, el identificador de FreeDB, el índice del CD y las sumas de verificación. El identificador de disco está también en las etiquetas.

Con **Reetiquetar** eliges una carpeta de álbum. El programa busca de nuevo, también por un artista o álbum cambiado. **Escribir etiquetas** actualiza después las etiquetas, los nombres de archivo, la carpeta y la carátula. No necesitas el CD. Mp3tag también puede editar los archivos. Si les cambias el nombre allí, Reetiquetar ya no los encuentra.

## Ajustes

Todo se configura en la ventana **Ajustes**. Los ajustes se guardan en `%APPDATA%\PhonoCrate\einstellungen.json`. Si hay un `einstellungen.json` junto al EXE, vale ese. Un clic en el signo de interrogación junto a un ajuste lo explica brevemente.

**En el Explorador:** Un clic derecho en una carpeta o en archivos de música muestra el menú **PhonoCrate** con **Reproducir**, **Editar**, **Añadir a la colección** y **Crear MP3**. En Windows 11 está en «Mostrar más opciones». Se desactiva en los ajustes y desaparece al desinstalar.

Marcadores para carpetas y nombres de archivo:

| Marcador | Significado |
|---|---|
| `{cdnr}` | Número de pista completo: 01, 02, o 101, 201 si hay varios CD |
| `{nr}` | Número de pista sin número de CD |
| `{titel}`, `{kuenstler}` | Título y artista de la pista |
| `{albumkuenstler}`, `{album}` | Artista y nombre del álbum |
| `{jahr}`, `{genre}` | Año, género |
| `{komponist}` | Compositor o, si falta, artista del álbum |
| `{sprecher}` | Narrador de un audiolibro, si no vacío |
| `{cd}`, `{cds}` | Número del CD, cantidad de CD |
| `{cdordner}` | «CD 1» si hay varios CD, si no vacío |
| `{format}` | FLAC o MP3 |

Una barra separa las carpetas. Para carpetas separadas por formato, usa por ejemplo `{format}/{albumkuenstler}/{album} ({jahr})`.

En **Nombres**, **Álbumes con varios CD**, eliges si todos los CD van en una carpeta o cada uno en la suya. En una carpeta, `{cdnr}` pone delante el número del CD: 101, 102, 201, 202. Con carpetas «CD 1» y «CD 2», cada CD empieza en 01. Al cambiar, el programa pregunta si debe adaptar los álbumes existentes. Los álbumes de un solo CD mantienen 01, 02. `{nr}` ya está incluido en `{cdnr}`. Con el selector **Numeración**, arriba en la ventana principal, eliges 01 o 101 a mano, incluso antes de insertar el CD. Vale hasta que lo cambies o cierres el programa.

Los DVD adicionales no se cuentan. Si falta el número de CD en los datos, escríbelo en la ventana principal, en «CD … de …».

## De dónde vienen los datos

- MusicBrainz para los datos de las pistas, Cover Art Archive para las carátulas: activados, gratuitos, sin cuenta. Wikidata solo cuando consultas una grafía.
- GnuDB, el sucesor de freedb: se consulta cuando MusicBrainz no está seguro. El servicio exige una dirección de correo. Escríbela en Ajustes, Datos, si no se omite.
- Discogs: This application uses Discogs' API but is not affiliated with, sponsored or endorsed by Discogs.
- Biblioteca Nacional de Alemania (Deutsche Nationalbibliothek): solo cuando buscas narradores de audiolibros, sin cuenta. Se envían el autor y el título.
- AcoustID: solo si haces clic en «Reconocer por el sonido», con tu propia clave gratuita.
- Base de datos de CUETools para comparar sumas de verificación: activada, sin cuenta. Solo se transmite el índice del CD.

La carpeta `Datenschutz` explica qué datos se envían (`es.md`).

## ¿La copia está libre de errores?

Después de leer, el programa compara cada pista con las sumas de verificación de otras personas:

- **Confirmada (n copias):** otros han leído exactamente los mismos datos. La copia está libre de errores.
- **Guardada, pero dudosa:** el resto del CD coincide con otras copias, esta pista no. Limpia el CD e insértalo de nuevo, entonces solo se vuelve a leer esta pista. Fuera del modo en serie no se expulsa solo.
- **No confirmada:** la base de datos no conoce esta edición. Esto no indica un error.

Las sumas de verificación de tu copia están en `cd-info.json` y en el registro. Para comprobar sin CD álbumes ya guardados: **Reetiquetar**, elige la carpeta del álbum, **Verificar copia**. Solo funciona con archivos FLAC. Si una pista difiere, el álbum va a la lista **Por completar**. Además, el programa relee cada archivo FLAC terminado y lo compara con lo que llegó del CD. Mientras lee, el PC no entra solo en suspensión.

AccurateRip no está incluido, porque exige un permiso de sus responsables.

## Teclado, lectores de pantalla y texto grande

- Todo funciona sin ratón. La tecla Tab va de campo en campo, las flechas sirven en listas y pestañas, la barra espaciadora pulsa botones y marca casillas.
- Los campos, las listas y las barras de progreso tienen nombre para lectores de pantalla como el Narrador de Windows o NVDA. Los mensajes se leen en cuanto aparecen.
- PhonoCrate sigue los temas de contraste de Windows y el tamaño del texto ajustado en Windows en «Accesibilidad». Un tamaño nuevo se aplica al reiniciar el programa.

Nadie lo ha probado todavía con un lector de pantalla. Si usas uno, cuéntanos en GitHub cómo te va.

## Si algo no funciona

Puedes seleccionar los textos con el ratón y copiarlos con Ctrl+C. En listas, botones y etiquetas, usa el botón derecho. **Copiar datos** en la ventana principal pone en el portapapeles todo lo relativo al CD insertado.

- La ventana se queda vacía o el programa no se inicia: envía `start.log`, `fehler.log` y, si existe, `haenger.dmp` desde `%APPDATA%\PhonoCrate`. Los archivos permanecen en tu PC hasta que los envíes.
- No se reconoce un CD: haz clic en **Leer CD** y comprueba el campo «Unidad» en Ajustes, Unidad.
- Dos unidades se estorban o van lentas: **Probar unidades** en los ajustes, en la pestaña de la unidad, lee primero por separado y luego a la vez, y te dice qué te conviene. No se guarda nada. Puedes copiar el informe.

## Compilarlo por tu cuenta

El código fuente está en [GitHub](https://github.com/spoa-app/phonocrate). Con el SDK de .NET 10:

    dotnet test tests/PhonoCrate.Tests
    dotnet test tests/PhonoCrate.App.Tests
    dotnet publish src/PhonoCrate.App -c Release -r win-x64 -o ausgabe

Las pruebas necesitan ffmpeg.

Bibliotecas usadas: Avalonia (MIT), Microsoft.Data.Sqlite (MIT), SQLite (dominio público), TagLibSharp (LGPL 2.1), libsndfile (LGPL 2.1, contiene LAME, mpg123 y FLAC, entre otros).

## Licencia

Copyright © 2026 SPoA.app. Bajo la licencia EUPL, versión 1.2 (`LICENSE.txt`, [versiones en todos los idiomas de la UE](https://interoperable-europe.ec.europa.eu/collection/eupl/eupl-text-eupl-12)). Las licencias de los componentes usados están en la carpeta `Lizenzen`.
