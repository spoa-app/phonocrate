# PhonoCrate 0.58.0

Guarda CD de áudio no Windows 10 e 11 (64 bits) como FLAC, MP3 ou ambos, com etiquetas, capas e nomes de ficheiro à tua escolha. O separador **DVD** guarda DVD.

## Primeiros passos

1. Transfere `PhonoCrate-…-Setup.exe` da [página de versões](https://github.com/spoa-app/phonocrate/releases/latest) e executa-o. Não são precisos direitos de administrador. Se preferires não instalar nada, extrai o ficheiro ZIP e faz duplo clique em `PhonoCrate.exe`.
2. Se o Windows mostrar «O Windows protegeu o seu PC», clica em **Mais informações** e depois em **Executar mesmo assim**. O aviso aparece porque o programa não está assinado. A soma de verificação (SHA-256) na página de versões mostra se a transferência é autêntica.
3. Escolhe pastas e formatos nas **Definições**. Se não mudares nada, FLAC e MP3 vão para `PhonoCrate`, na tua pasta de música.
4. Insere um CD de áudio.

## Instalar, atualizar, remover

O instalador coloca o PhonoCrate em `%LOCALAPPDATA%\Programs\PhonoCrate` para a tua conta do Windows, com uma entrada no menu Iniciar e, se quiseres, no ambiente de trabalho. Deixa-o aí: em pastas como `C:\Program Files`, a atualização integrada não pode substituir nada.

- **Atualizar à mão:** executa o instalador da nova versão. Reconhece a instalação existente e substitui apenas o programa. Se o PhonoCrate ainda estiver aberto, propõe fechá-lo.
- **Se usavas o ZIP:** o instalador encontra essa cópia e propõe substituí-la. Os atalhos, o arranque automático e as definições são transferidos, os ficheiros antigos do programa são removidos e os teus próprios ficheiros na pasta ficam. Se estiver em `C:\Program Files`, o Windows pede uma vez direitos de administrador.
- **Remover:** nas definições do Windows, em Aplicações. As definições, a coleção e a música ficam.

## Idioma

O programa está disponível em 48 línguas: as 24 línguas oficiais da UE e ainda romanche, alemão suíço, norueguês, ucraniano, turco, árabe, hebraico, japonês, africâner, islandês, luxemburguês, catalão, galês, albanês, sérvio, macedónio, chinês simplificado, coreano, hindi, russo, persa, vietnamita, indonésio e filipino. Em árabe, hebraico e persa, as janelas vão da direita para a esquerda. O instalador propõe a língua do Windows e aí podes escolher outra. Sem o instalador, o programa segue o Windows; se a língua não estiver disponível, usa o inglês. Podes mudá-la em Definições, Saída, no topo. Depois o programa reinicia.

Se uma tradução soar mal, podes melhorá-la: **Abrir ficheiros de idioma**, junto à escolha do idioma, mostra a pasta própria, com um modelo de todos os textos e uma breve explicação. Aí também podes acrescentar uma nova língua. Este manual existe em português, alemão, inglês, francês, espanhol, italiano e maltês; em todas as outras línguas abre-se o inglês. Encontra-lo no ficheiro ZIP e em Definições, Ajuda e informações, **Abrir manual**; o botão mostra-o no navegador. «Novidades» só existe em alemão. Os marcadores como `{titel}` e as pastas «Alte Fassungen» (versões antigas) e «PhonoCrate-Protokolle» (registos) têm o mesmo nome em todas as línguas, para que uma coleção continue a bater certo depois da mudança.

## Experimentar sem CD

Na linha de comandos, na pasta do programa:

- `PhonoCrate.exe --demo` simula um CD conhecido.
- `PhonoCrate.exe --demo-unbekannt` simula um CD desconhecido. Escreve por exemplo «Die Demoband» como artista.

A demonstração guarda ficheiros reais na pasta dos CD extraídos e usa dados inventados.

## O que acontece quando inseres um CD

- **Correspondência clara:** o programa carrega os dados e a capa, guarda tudo e ejeta o CD. Depois podes inserir o seguinte. Depois de ejetado, o último CD lido continua visível até inserires um novo. Assim podes corrigi-lo logo: muda o artista, o álbum, o número do CD ou os títulos, ou procura na internet, e depois **Gravar etiquetas**. Isso altera etiquetas, nomes de ficheiros e pasta. Enquanto houver algo por guardar, o CD seguinte espera. Para desativar: Definições, **Unidade**.
- **Nenhuma correspondência, ou nenhuma segura:** não guarda nada e avisa-te com um som. Escreve o artista e/ou o álbum e prime Enter. Se um álbum encontrado corresponder no número e na duração das faixas, o resto é automático. Caso contrário, escolhe a edição certa na lista e clica em **Guardar**.
- **Código de barras em vez do nome:** escreve o número sob o código de barras no campo **Código de barras** e prime Enter. Um leitor de mão que funcione como teclado também serve, mesmo com o cursor em artista ou álbum. A procura usa o MusicBrainz. Nem todos os CD têm lá o código de barras; nesse caso, procura pelo nome.
- **Digitalizar o código de barras:** **Digitalizar**, ao lado do campo, abre uma janela com duas opções. **Webcam:** segura a parte de trás da caixa à frente dela; a janela fecha-se logo que o número é reconhecido. **Telemóvel:** digitaliza o código QR com a aplicação da câmara e, na página que se abre, fotografa o código de barras. A janela fica aberta para os CD seguintes. Não precisas de instalar nada, mas o PC e o telemóvel têm de estar no mesmo Wi-Fi. Se a firewall do Windows perguntar, permite redes privadas. As imagens são analisadas apenas no teu PC e não são guardadas.
- **Discogs como segunda fonte:** se o MusicBrainz não encontrar nada seguro para um código de barras ou um nome, o programa pergunta ao Discogs. Precisas lá de uma conta gratuita e de uma chave própria: **Definições > Dados dos títulos > Obter chave**, clica em “Generate new token” no Discogs e cola-a. Não precisas de criar uma aplicação. Sem chave ou sem a caixa marcada, o Discogs fica desligado. De lá vêm apenas dados do álbum, não capas. Uma ligação por cima da lista de faixas mostra quando os dados são do Discogs.
- **Não se encontra em lado nenhum:** escreve os títulos à mão e clica em **Guardar**. Se o MusicBrainz ainda não conhecer o CD, aparece **Adicionar ao MusicBrainz**: o navegador abre-se com os dados preenchidos, tu verificas e envia-los lá com uma conta gratuita. Só CD originais comprados, nada de gravados em casa nem cópias, e só dados da capa ou do CD. Vê primeiro se o álbum já lá está. Se o MusicBrainz não responder, a janela oferece **Ver de novo**. Assim que mudas alguma coisa, a linha **Edição** desaparece. **Mostrar de novo os resultados** trá-la de volta, e o que escreveste está lá como **Dados próprios**. Se faltar a capa, **Procurar capa** abre o Cover Art Archive e o Google Imagens com os teus dados. Ou arrasta uma imagem do navegador ou do Explorador para a zona da capa, **Ctrl+V** também funciona. **Recortar** faz dela um quadrado sem margens; na coleção está na capa grande e em **Editar**.
- **Erros de leitura:** o CD fica na unidade e a faixa afetada fica assinalada na lista de faixas e no registo. O álbum aparece depois na lista **Por completar**. Se a unidade encravar cinco minutos ao todo numa faixa, passa à seguinte. **Ejetar** também funciona durante a leitura e cancela-a.
- **Proteção anticópia:** a partir do ano 2000 houve CD com um índice propositadamente errado. O programa avisa e não os lê. Se um CD ou DVD não for legível, abre-se uma janela com o motivo e o botão **Ejetar**. Não interrompe nada nem tira o teclado a outros programas. Desativa-se nas definições, no separador da unidade.
- **Faixas escondidas:** Alguns CD têm, antes da primeira música, música que nenhum leitor mostra. O programa procura-a e guarda-a como faixa 0. Nem todas as unidades conseguem ler essa parte. Se desmarcares a faixa, depois não conta como em falta.
- **CD antigos com pré-ênfase:** Alguns CD, sobretudo dos anos oitenta, têm agudos reforçados que só os leitores de CD voltam a baixar. O programa deteta isso e corrige ao guardar. A comparação é feita antes, com os dados inalterados.
- **Videoclipes:** alguns CD de música também contêm vídeos. O programa guarda-os junto da música, como original, como MP4 ou ambos. Antes podes mudar o nome, e na coleção podes ver o vídeo. Escolhe-se nas definições, no separador da saída. MP4 precisa de ffmpeg.

Em Definições, Unidade, podes desativar a gravação automática. Aí também podes escolher que os CD desconhecidos sejam guardados sem perguntar, para os etiquetares mais tarde.

Ao inserir um disco, a janela principal muda para o separador **CD** ou **DVD**, desde que no outro não haja nada a decorrer nem por guardar. Isto e os dois últimos pontos também se desligam em Definições, Unidade.

## Muitos CD seguidos: modo em série

Marca **Modo em série** no topo da janela principal. O programa lê então cada CD sem perguntar e ejeta-o, mesmo que algo não esteja claro. Ao ativá-lo, a gaveta abre-se se não houver nenhum CD na unidade. Fica ativo até o desativares.

Os CD duvidosos juntam-se na lista **Por completar**. O botão aparece assim que houver algo nela:

- **Faltam artista e título:** a música já está guardada, por agora em «Artista desconhecido». Clica em **Acrescentar títulos**, procura o álbum e clica em **Gravar etiquetas**. Os ficheiros e as pastas recebem então os nomes certos. Não precisas do CD.
- **Faixas duvidosas:** limpa o CD e insere-o de novo. O programa reconhece-o e volta a ler apenas essas faixas.

Os álbuns concluídos desaparecem sozinhos. A lista também funciona sem o modo em série e está em `nacharbeiten.json`, junto às definições.

Se o programa não conseguir escrever, por exemplo porque o disco está cheio, o CD fica na unidade e a série para.

## Coleção

Os artistas estão à esquerda, com os seus álbuns ao lado; o álbum escolhido, com a capa e as faixas, está à direita, ou por baixo em janelas estreitas. Se estiverem marcados vários álbuns, as faixas de todos aparecem à direita, um álbum por baixo do outro. Os botões em baixo aplicam-se aos álbuns marcados ou, se marcares faixas à direita, só a essas. Tudo o que diz respeito à coleção inteira está em **Mais ações**: Importar música antiga, Transferir para o leitor, Comparar duplicados, Acrescentar capas em falta, Exportar lista. Por cima da lista escolhes a ordem: **Por artista**, **Por título do álbum** ou **Por ano**.

Clica num artista à esquerda para ver só os seus álbuns, ou em **Todos os artistas** para voltar a ver tudo. Por cima da lista podes mudar para **Compositores**, por exemplo para a música clássica. O programa memoriza isso para cada área. Os álbuns sem essa indicação estão em **Sem compositor**; preenche-a aí com **Editar**, também para vários álbuns de uma vez. Para ver só os álbuns, escolhe em cima à direita **Álbuns** em vez de **Artistas e álbuns**. Da próxima vez, a coleção abre da mesma forma.

A coleção é uma janela própria, com o seu lugar na barra de tarefas. Se fechares a janela principal, a coleção continua aberta e a música não para. **Mostrar a janela principal**, entre as outras ações, trá-la de volta, e também a inserção de um CD ou DVD. O programa termina quando as duas janelas estão fechadas. Mudas isto nas definições, no primeiro separador, com **Coleção numa janela própria**. Com **Abrir a coleção ao iniciar** aparece logo. As **definições** abrem-se aqui com a roda dentada em cima à direita, como na janela principal.

O botão **Coleção** mostra todos os CD da pasta da coleção. A pesquisa também encontra partes de palavras em título, artista, álbum, género e ano. Várias palavras restringem mais o resultado, os acentos não contam. Também podes limitar os anos e alternar entre **Álbuns** e **Faixas individuais**. A lista **Todos os CD** por baixo da pesquisa mostra o que falta e em quantos CD. Escolhe uma entrada para veres só esses; com **Selecionar tudo** e **Editar** mudas todos de uma vez:

- **Sem capa:** não há nenhuma imagem nem na pasta nem na música.
- **Incompletos:** faltam ficheiros de música.
- **Duplicados:** o mesmo CD ou o mesmo álbum está guardado mais do que uma vez. És tu que decides o que lhes acontece, vê abaixo.
- **Sem ano**, **Sem género:** falta esse dado no álbum.
- **Sem dados:** ainda faltam o artista e os títulos.
- **Lidos com dúvidas:** pelo menos uma faixa não pôde ser lida com segurança ou difere de todas as cópias conhecidas.
- **Com perdas:** Estes álbuns só existem em MP3 ou num formato semelhante.
- **Qualidade baixa:** Pelo menos uma faixa está tão comprimida que se nota ao ouvir.

Cada álbum e cada faixa mostram a sua qualidade, de **original confirmado** (outras pessoas leram os mesmos dados do mesmo CD) até **baixa**, passando por **sem perdas**, **muito boa** e **boa**, juntamente com o formato e a taxa de bits. Passa o rato por um álbum para a veres em cada faixa. O programa lê para isso os dados técnicos do ficheiro: não consegue saber se um ficheiro FLAC foi antes um MP3. Só o original confirmado tem uma origem certa.

A janela pode ficar aberta durante a extração. Mostra apenas os CD que este programa guardou ou importou, porque os reconhece pelo `cd-info.json`.

Tudo está numa base de dados SQLite, `sammlung.db`, junto às definições. Podes escolher outra pasta no instalador ou em Definições, Saída; uma base de dados existente muda-se também. Usa um disco deste PC, não uma unidade de rede: se a ligação cair, a base de dados pode danificar-se. Podes abri-la com programas como o DB Browser for SQLite, mas não a alteres: o que conta são os ficheiros `cd-info.json` nas pastas dos álbuns. Se apagares a base de dados, o programa reconstrói-a no próximo arranque.

Se a pasta da coleção não estiver acessível, por exemplo porque o NAS está desligado, a coleção mostra o último estado conhecido.

**Exportar lista** guarda toda a coleção ou o resultado da pesquisa como PDF para imprimir e enviar, ou como tabela (CSV) para o Excel. Escolhes se contém só os álbuns ou também todas as faixas, e se a qualidade é indicada. As pastas só aparecem se marcares a caixa: revelam onde está a tua música, por isso deixa-as de fora se passares a lista a outros.

**Procurar capa:** se faltar a capa, ao lado do álbum escolhido aparecem **Procurar capa** e **Escolher imagem do PC**. A procura mostra capas da Internet para o artista e o álbum, também de edições diferentes. Se não encontrar nada, encurta o título. A imagem escolhida vai para a pasta e para os ficheiros de música, tudo o resto fica como está. Se nenhuma servir, **Procurar imagens no Google** abre o teu navegador com o artista e o álbum. Aí, clica com o botão direito na imagem, escolhe «Copiar imagem» e clica no programa em **Colar imagem** ou prime Ctrl+V. Também podes arrastar para a janela a imagem do navegador ou um ficheiro de imagem. As imagens da rede podem estar protegidas por direitos de autor.

**Uniformizar grafias:** se um artista, álbum ou título aparecer na coleção com grafias diferentes, como «AC-DC» e «ACDC», o botão **Grafias** por cima da lista mostra o número de propostas. Aí vês as grafias com a capa e o número de álbuns. Um clique fixa a certa, ou escreves outra, por exemplo «AC/DC». Em caso de dúvida vale o que está na capa. **Ver na internet** pergunta ao MusicBrainz e ao Wikidata. Depois o programa uniformiza todos os álbuns em segundo plano, e a grafia vale também para CD novos e música importada. Em **Fixadas** alteras ou eliminas a grafia e anulas as alterações. A frequência com que o programa procura novas diferenças define-se em Definições, Dados dos títulos, em **Verificar grafias**, incluindo «Nunca». Por si só, altera apenas o que fixaste. Os ficheiros e as pastas mantêm o nome, a não ser que marques **Mudar os nomes de ficheiros e pastas segundo o padrão**. Também são verificados erros de escrita como «Alanis Morrisette» e o compositor. Na janela principal e ao editar, o programa pergunta logo por baixo do campo do artista, por exemplo: Querias dizer «Alanis Morissette»? Para isso envia o nome ao MusicBrainz, se estiver ligado. Só muda alguma coisa se aceitares. Se mudares o artista do álbum, as faixas com o mesmo nome mudam também.

**Coletâneas:** consoante a fonte, os álbuns de vários artistas aparecem como «Various», «VA», «Diverse» ou semelhante. Ao extrair, importar e editar, o programa transforma isso sempre em «Various Artists», nas etiquetas, no nome da pasta e na coleção. Os artistas de cada faixa ficam. Nas definições, no separador dos dados dos títulos, podes desativar **Um só nome para coletâneas** ou escrever outro nome. O programa não altera sozinho os álbuns que já estão na coleção, propõe-nos em **Grafias**.

**Pasta:** junto ao álbum escolhido aparece a pasta onde estão os ficheiros. Um clique abre-a.

**Os álbuns com vários CD** aparecem na lista como um só álbum, com os CD separados à direita. Se os ficheiros tiverem nomes diferentes da definição, um botão junto ao álbum muda-os, após uma pré-visualização. Para toda a coleção, usa **Uniformizar numeração** em **Mais ações**. A mudança corre em segundo plano e podes continuar a ouvir música e a ler CD. Podes cancelar: os álbuns prontos ficam assim, os outros não mudam. Se a unidade desaparecer a meio, o programa repõe o álbum começado no próximo arranque. As listas de reprodução acompanham.

**CD divididos:** se as faixas de um CD estiverem na coleção como dois álbuns, por exemplo 1 a 14 e 15 a 17, **Juntar** volta a fazer deles um só. Se os CD de um álbum tiverem títulos ligeiramente diferentes, **Uniformizar títulos do álbum** uniformiza-os.

**Capa grande:** um clique na capa mostra-a em grande, com uma ligação para procurar o álbum na internet. Nas faixas soltas, **Procurar capa** vale para uma música.

**Acrescentar capas em falta:** a capa está em cada pasta de álbum como `cover.jpg` e `folder.jpg`, porque os leitores procuram nomes diferentes. O botão acrescenta os ficheiros em falta aos álbuns mais antigos e não altera os existentes. Os nomes escolhem-se em Definições, Capa. Se uma imagem transferida tiver mais de 600 KB, o programa usa por si a versão mais pequena.

**CD repetidos:** se inserires um CD que já está guardado por completo, ouves um som de aviso e o programa diz-te onde está. Não volta a ser lido. Se mesmo assim o quiseres ler de novo, põe «O ficheiro já existe» em «Substituir» nas definições.

## Comparar duplicados

**Comparar duplicados** na janela **Coleção** mostra lado a lado os CD, álbuns e canções guardados mais do que uma vez, com pasta, tamanho, formato e qualidade. Quando há uma diferença clara, aparece uma recomendação. Não há nada selecionado: decides para cada versão se fica, muda de lugar ou é eliminada. Fica sempre uma versão na coleção, e o programa verifica antes se ela está mesmo lá.

- **Mover:** a versão vai para uma pasta à tua escolha fora da coleção.
- **Eliminar:** os ficheiros vão para a reciclagem. Em pens USB perdem-se para sempre. Em unidades de rede podem perder-se para sempre, a não ser que o NAS tenha a sua própria reciclagem.

**Versões:** se um álbum estiver guardado mais do que uma vez, **Comparar versões** ao lado abre só as versões dele. **Aceitar a recomendação** mantém a versão recomendada e marca as outras para arrumar: vão para a reciclagem, ou são movidas onde não a há. Só **Arrumar** o executa, depois de te perguntar. Por baixo estão as faixas das versões lado a lado, tal como estão de facto nas pastas, com duração e qualidade. As diferenças e as faixas em falta estão a negrito. Na lista de todos os duplicados, **Comparar faixas** mostra-as. O que melhor se ajusta aparece a verde-claro e com um visto.

Uma canção que está num álbum e num best of não conta como duplicada. Para ver também essas canções, marca **Mostrar também canções que estão em vários álbuns, por exemplo num best of**. Se eliminares uma, esse álbum deixa de estar completo; o programa avisa. O que foi feito fica registado em `PhonoCrate-Protokolle`.

## Música clássica, bandas sonoras e audiolivros

O programa divide os álbuns pelas áreas **Música**, **Clássica**, **Bandas sonoras**, **Audiolivros**, **Sons da natureza** e **Sons e efeitos**. Guia-se pelo género, nos CD também pelo MusicBrainz, e conta os ficheiros M4B como audiolivros. Tudo fica numa só coleção, onde podes mostrar uma área sozinha. Se o programa se enganar, muda a **Área** na janela principal ou em **Editar**, também para vários álbuns de uma vez. Se escolheres tu a área, o programa preenche também o género correspondente, por exemplo «Audiolivro». Fica em primeiro lugar, os géneros existentes ficam a seguir, separados por ponto e vírgula, e valores sem significado como «misc» desaparecem. Se mudares de novo de área, desaparece. Em Definições, **Áreas**, escolhes para cada área qual é o género e se é preenchido. Se o programa reconhecer a área sozinho e o género da fonte não condisser, o adequado fica à frente: numa banda sonora, «Classical» passa a «Bandas sonoras; Classical».

**Géneros como etiquetas:** Na janela principal e em **Editar**, cada género aparece como etiqueta. Escreve um e carrega em Enter para o adicionar, o ✕ remove-o, e por baixo estão os géneros mais frequentes da tua coleção para clicar. O primeiro é o género principal e está a cores; um clique noutro põe-no à frente. Na coleção, um clique num género junto à capa mostra todos os álbuns desse género.

**Áreas tuas:** em Definições, **Áreas**, crias as tuas, por exemplo para canções infantis. Podes mudar o nome, ordenar e desativar todas menos Música, e remover as tuas. Com as **Palavras-chave** o programa classifica sozinho: contam no género e como palavras inteiras no título do álbum. Um género conhecido vem antes do título, por isso uma banda sonora de «Star Trek» continua em Bandas sonoras. O que defines à mão mantém-se sempre. Se removeres uma área, o programa pergunta para que outra vão os seus álbuns. Os ficheiros ficam onde estão.

**Pastas próprias:** de origem, todas as áreas usam as mesmas pastas. Em Definições, **Áreas**, dás a cada área a sua, por exemplo `Clássica/{komponist}/{album}`. Fica dentro da coleção. Vale para álbuns novos. Os existentes mudam de lugar quando os selecionas e os guardas em **Editar**; antes vês uma pré-visualização.

**Os audiolivros** importam-se como a música antiga. Os ficheiros M4B ficam sem alterações e mantêm os capítulos. Se faltarem números de faixa, vale a ordem dos nomes dos ficheiros. As listas de reprodução por regras só incluem audiolivros se indicares o género deles. No campo **Lido por** estão os narradores, separados por vírgulas. Só aparece nos audiolivros, na janela principal, em **Editar** e na coleção, e a pesquisa encontra-os. O artista continua a ser o autor. Fica guardado num campo próprio do ficheiro (`NARRATOR`) e, se estiver livre, no campo compositor, porque alguns leitores de audiolivros só procuram aí. Se faltar o narrador em álbuns da coleção, ajuda **Procurar narradores**, junto do álbum ou em **Mais ações** para todos. Escolhe uma sugestão da internet ou lê o nome na capa grande. Nada é guardado antes da pré-visualização.

## Editar etiquetas e capas

Seleciona um álbum na **Coleção**, ou vários com Ctrl e Shift, e clica em **Editar**. Também funciona com faixas individuais, se mudares no topo para **Faixas individuais**.

**Reconhecer pelo som:** se os títulos faltarem ou estiverem errados, clica em **Reconhecer pelo som** na janela **Editar**. O programa ouve os primeiros dois minutos de cada título e pergunta ao serviço AcoustID. Vês todas as sugestões, as seguras já estão assinaladas, e escolhes o que é aplicado. Se vários títulos estiverem juntos num álbum, sugere também o álbum. Como sempre, só se guarda depois da pré-visualização. O AcoustID exige a cada utilizador uma chave própria gratuita, e o programa pede-a da primeira vez. O serviço normalmente não conhece música gravada por ti.

**Desfazer:** Depois de uma alteração aparece em baixo o botão **Desfazer**. Repõe etiquetas, nomes de ficheiros, pastas e capas de todos os álbuns dessa alteração, mesmo que tenham sido muitos. Funciona para a última alteração e enquanto o programa estiver aberto.

**Sem passar pela coleção:** arrasta a pasta de um álbum ou os seus ficheiros do Explorador para a janela principal ou para a coleção. Também funciona com álbuns que ainda estão na pasta dos CD copiados. A pasta precisa do ficheiro `cd-info.json`. Se a pasta estiver noutro sítio, por exemplo numa pen, só mudam as etiquetas e os nomes dos ficheiros, e a pasta mantém o nome.

- **Campos comuns:** artista, álbum, ano e género valem para todos os álbuns selecionados. Onde diferem, aparece «‹manter›» e cada álbum conserva o seu valor. «‹limpar›» remove o ano ou o género. A lista pendente contém os valores já usados.
- **Faixas:** na lista mudas números, títulos e artistas um a um. **Preencher** põe um artista em todas as faixas da lista. Se mudares o artista do álbum, as faixas do mesmo artista mudam também, os convidados ficam.
- **Juntar vários CD:** seleciona-os, dá a todos o mesmo nome de álbum e marca **Numerar os CD por esta ordem**. Conta a ordem da lista.
- **Capa:** uma imagem escolhida substitui a capa de todos os álbuns selecionados. Para um só álbum, o programa pode procurar na Internet.
- **Mudar nomes:** os ficheiros e as pastas recebem nomes segundo o teu padrão. Sem a marca, só mudam as etiquetas. Se tiveres o mesmo CD duas vezes, o segundo recebe uma pasta própria, terminada em «(2)».

**Pré-visualização** mostra cada alteração com o valor antigo e o novo, e os nomes de ficheiro antigos e novos. Só **Guardar** as grava. Depois encontras uma tabela com as alterações na coleção, em `PhonoCrate-Protokolle`.

O álbum, o ano, o género, o compositor, a área e a capa valem sempre para um álbum inteiro, não para faixas individuais. O programa não toca noutras etiquetas, como o comentário. Para isso há o Mp3tag.

## Ouvir música

Na **Coleção**, marca álbuns ou faixas e clica em **Reproduzir**. Um duplo clique também funciona. Um duplo clique numa faixa reproduz o álbum a partir daí, e a faixa atual fica assinalada. A barra em baixo mostra o que está a tocar, com pausa, seguinte, aleatório, repetir e volume.

- **Fila de espera:** o botão com as linhas na barra abre-a. Arrasta para lá álbuns ou faixas com o rato e muda a ordem, ou usa os botões e a tecla Alt com as setas.
- **Transição:** define até 12 segundos na fila. Desligada, as faixas seguem-se sem pausa, o ideal para álbuns ao vivo e música clássica.
- **Visualização da música:** por cima da barra na coleção, com dois ponteiros como num leitor de cassetes, com barras por altura do som ou como forma de onda. Verde é normal, laranja alto, vermelho perto do limite. Um clique no título recolhe-a.
- **Equalizador:** também por cima da barra, no início recolhido e desligado. Dez controlos de 31 Hz a 16 kHz, modelos prontos como **Realçar graves** ou **Clássica** e os teus. Um duplo clique põe um controlo a zero. Com **De acordo com a área** o modelo muda sozinho, por exemplo para audiolivros. Só altera o que ouves, nunca os ficheiros, e baixa o volume para que nada distorça. No equalizador escolhes 5, 10, 15 ou 31 bandas e podes introduzir as tuas em **Frequências**.
- **Ao lado em vez de em baixo:** Em Definições, **Vista**, colocas o indicador e o equalizador à esquerda ou à direita, cada um por si. Se a janela for demasiado estreita, ficam em baixo.
- **Ganhar espaço:** Um clique no título recolhe intérpretes, álbuns, capa ou faixas numa tira estreita, o clique seguinte repõe-nos. **Compacto** deixa só álbuns e faixas, **Mostrar tudo** repõe tudo.
- **Ver menos:** Nas definições, em **Vista**, desmarca tudo o que não precisas nas janelas ou clica em **Só o essencial**. As funções ficam, só desaparece a apresentação. Avisos e erros vês sempre.
- **O que vem a seguir:** na coleção e na fila, a faixa atual está a verde e tem um ▶. A seguinte é amarelo-claro (+1), a que vem depois amarelo mais escuro (+2) e a terceira laranja-claro (+3). O Auto-DJ também define as três seguintes com antecedência, assim que conhece o tempo delas. Se mudares algo de sítio, a ordem muda logo.
- **Auto-DJ:** o botão com os auscultadores na barra liga-o. Escolhe da fila a faixa cujo andamento melhor se ajusta, ajusta o andamento até 8 % sem mudar a altura do som e mistura as duas no compasso. Depois, a faixa volta ao seu próprio andamento. O que moves tu fica no seu lugar. Se nenhum andamento servir ou não houver um ritmo claro, faz uma transição simples. Da primeira vez determina o andamento em segundo plano, alguns segundos por faixa. Não altera os teus ficheiros de música, só a ordem da fila.
- **Dois pratos:** o botão com os dois discos na barra abre-os, para misturares tu mesmo. Arrasta faixas da coleção ou da fila para o prato A e o prato B. Ao carregar uma faixa pela primeira vez, o programa determina tempo, compasso e forma de onda. Em cima correm as duas formas de onda, uma sobre a outra: azul é o baixo, cinzento o resto, as linhas inteiras marcam o início de cada compasso e os traços curtos as outras batidas. **No compasso** assume o tempo e o compasso do outro prato, o tom não muda. À mão mudas o tempo até 16 %, um duplo clique no controlo repõe-no. Com o controlo de transição passas de um prato para o outro, **Passar para o outro** faz isso em 8 segundos. Os pratos e o leitor normal nunca tocam ao mesmo tempo. Se fechares a janela, a música para. Não há pré-escuta com auscultadores.
- **Sem modo DJ:** se não quiseres ver nem Auto-DJ nem pratos, tira o visto de **Mostrar o modo DJ** nas definições, em **Vista**.
- **Mesmo volume para todas as faixas:** o programa mede cada faixa na primeira audição e guarda o resultado junto das definições. Não altera os ficheiros de música. Um álbum reproduzido por ordem mantém as suas passagens suaves e fortes.
- **Formatos:** o programa reproduz sozinho FLAC, MP3, OGG, Opus, WAV e AIFF. Para M4A, M4B, WMA e outros precisa do ffmpeg.

Se a unidade de rede falhar por instantes, a faixa atual normalmente continua, porque já está na memória.

## Listas de reprodução

Na janela **Coleção**, **Listas de reprodução** abre as tuas listas. Há dois tipos:

- **À mão:** marca álbuns ou faixas e clica em **Adicionar a uma lista**. Muda a ordem com **Mover para cima** e **Mover para baixo**.
- **Preencher segundo regras:** indica género, anos ou palavras, por exemplo rock de 1980 a 1989. A lista contém então todas as faixas correspondentes e inclui as novas por si só.

Cada lista é um ficheiro M3U8 na pasta `Playlists` da coleção. O VLC e outros leitores abrem-no. **Reproduzir** reprodu-la no PhonoCrate e **Abrir noutro leitor** abre-a no programa predefinido do Windows. Se mudares o nome das faixas ou as substituíres por uma versão melhor, o programa atualiza as listas.

**Transferir para o leitor** leva as listas e guarda-as no leitor como `.m3u`, porque a Bluesound só menciona essa extensão. Depois manda o leitor reindexar. Ainda não foi experimentado num Bluesound Vault.

## Extrair em A, colecionar em B

Em Definições, Saída, há duas pastas: **Guardar CD extraídos em** e **Pasta da coleção**. Se a segunda estiver vazia, é a mesma pasta. Assim podes extrair depressa para o disco local e ter a coleção no NAS.

Se as pastas forem diferentes, na janela **Coleção** aparece um botão para **adicionar os CD extraídos** assim que houver algo à espera. Mostra uma pré-visualização e copia os CD para a coleção com verificação, somas de verificação e registo. Os ficheiros locais ficam até os apagares. Em ambos os casos, o programa avisa quando já tens um CD. Nenhuma das pastas pode estar dentro da outra.

«Cópia de segurança da coleção» e «Transferir para o leitor» partem sempre da coleção.

## Guardar DVD

O separador **DVD** converte os DVD de filmes em ficheiros MP4 e os DVD de dados em ficheiros ISO. Quando inseres um DVD, o programa muda para esse separador e começa, se «Os novos DVD são guardados de imediato» estiver ativo. A pasta de destino, os formatos e a qualidade estão aí, em **Definições**.

- O programa deteta os DVD protegidos contra cópia e avisa. Não os guarda, nem como ISO ou pasta, porque teria de contornar a proteção.
- Antes de guardar escolhes com as caixas que títulos se tornam MP4 ou MKV e, se quiseres, dás-lhes nomes de ficheiro próprios. Os títulos curtos começam desmarcados. O ISO e a pasta contêm sempre o DVD completo. A cópia automática usa a seleção inicial.
- **Ler DVD** recomeça com o DVD inserido, **Ejetar** abre a gaveta.
- Se a unidade não responder durante a leitura, podes **Cancelar** ou **Ejetar** a qualquer momento. Se durante 60 segundos não vier nada do disco, o programa para sozinho e diz o motivo. O tempo muda-se nas definições de DVD, na parte avançada.
- Se a pasta já existir ou o DVD já estiver guardado, decide a definição. Com **Perguntar**, o programa espera pela tua resposta. Às definições de DVD também chegas pela roda dentada.
- Enquanto um CD é lido ou o modo em série está ativo, a deteção de DVD fica parada. Ao contrário, os CD esperam enquanto um DVD é guardado.
- Para MP4 há dois extras, ambos desativáveis nas definições de DVD. **Movimento fluido** converte concertos e gravações de televisão para 50 em vez de 25 imagens por segundo, os filmes de cinema ficam como estão. **Manter também o som original** junta à faixa estéreo o som do DVD sem perdas, também em surround. Esta segunda faixa escolhes no leitor.
- Para MP4 é preciso o ffmpeg, ver abaixo.

## Atualizações

Em Definições, **Atualizações**, vês se há uma nova versão e o que muda. O botão de atualização transfere-a do GitHub, verifica a soma de verificação e substitui `PhonoCrate.exe`. As definições e a coleção ficam. O programa verifica no arranque e depois de seis em seis horas. Enquanto houver uma nova versão, a roda dentada e o separador **Atualizações** ficam a cores. Não instala nada por si. O programa só corre uma vez: um segundo arranque traz a janela aberta para a frente. Depois de uma atualização, **Reiniciar agora** aparece no topo da janela principal. Se algo ainda estiver a decorrer, o programa espera até terminar.

Se uma nova versão não arrancar, a anterior está ao lado como `PhonoCrate.alt.exe`.

## Antes «CD-Ripper»

Até à versão 0.12.0, o programa chamava-se CD-Ripper. Se o ficheiro do programa ainda se chamar `CD-Ripper.exe`, passa a `PhonoCrate.exe` no próximo arranque. O arranque automático e os atalhos no ambiente de trabalho, no menu Iniciar e na barra de tarefas são adaptados. Os atalhos noutros sítios têm de ser criados de novo.

Desde a versão 0.15.0, as pastas também se chamam PhonoCrate. No primeiro arranque, `%APPDATA%\CdRipper` e `%LOCALAPPDATA%\CdRipper` mudam de nome e as definições mantêm-se. Uma pasta `CD-Ripper` na tua pasta de música fica e continua a ser usada. Se alguma estiver em uso, fica como está e o próximo arranque tenta de novo. Na coleção, `CD-Ripper-Protokolle` passa a `PhonoCrate-Protokolle`. As cópias de segurança mantêm o seu ficheiro `cd-ripper-sicherung.json`. Todas as outras pastas que escolheste ficam como estão.

## ffmpeg

O programa gratuito ffmpeg converte formatos de música antigos e filmes em DVD. Não é preciso para extrair CD. Não faz parte do pacote:

- Se já houver um ffmpeg adequado no PC, o programa encontra-o e usa-o. Procura junto a `PhonoCrate.exe`, no caminho de pesquisa do Windows, no winget, Chocolatey e Scoop e nas pastas de programas. As versões reduzidas sem os formatos necessários são ignoradas.
- Caso contrário, um clique transfere-o (39 MB, pouco mais de 100 MB depois de extraído): onde fizer falta, ou em Definições, **Atualizações**. A fonte é o pacote [imageio-ffmpeg](https://pypi.org/project/imageio-ffmpeg/) com a versão para Windows de [gyan.dev](https://www.gyan.dev/ffmpeg/builds/). A soma de verificação e o arranque são controlados antes de substituir uma versão anterior. Depois está em `%LOCALAPPDATA%\PhonoCrate\ffmpeg`.
- Em **Atualizações** vês a versão, o local e se há uma versão mais recente do ffmpeg transferido. O programa não altera um ffmpeg instalado noutro sítio.

## Importar música antiga

Leva para a tua coleção a música de pastas antigas, por exemplo de um Bluesound Vault ou de um disco de cópias.

1. Abre a **Coleção** e clica em **Mais ações**, **Importar música antiga**.
2. Indica como destino a pasta da nova coleção, por exemplo `\\NAS\Música\Coleção`. Não pode ser a mesma que uma pasta antiga. O programa memoriza-a.
3. Adiciona uma ou várias pastas antigas, também caminhos de rede, e clica em **Criar pré-visualização**. Este passo só lê.
4. Revê a pré-visualização. A marca decide o que é incluído. Passa o rato sobre um álbum para veres os nomes de ficheiro antigos e novos.
5. Clica em **Copiar**.

O que significa a pré-visualização:

- **Prontos:** estão todos os dados. O álbum é copiado, renomeado e etiquetado. Se faltar algo, o programa procura-o na Internet. Os dados existentes ficam.
- **Duplicados:** o álbum já está na coleção, ou em melhor versão numa das pastas antigas. FLAC vem antes de MP3, completo antes de incompleto. Não é copiado nem apagado. Se o MP3 estiver ativo nas definições, as versões MP3 existentes são incluídas além do FLAC.
- **Versão melhor:** O álbum já existe, mas aqui soa melhor. A pré-visualização mostra a qualidade das duas versões e uma recomendação, e a caixa está marcada. Ao copiar só são substituídas as faixas melhores; as etiquetas, os nomes dos ficheiros e a capa da coleção mantêm-se. Os ficheiros anteriores vão para a pasta `PhonoCrate-Ersetzt` da coleção, ordenados por data. Podes esvaziá-la à mão.
- **Duvidosos:** faltam o artista, o álbum ou os títulos e não foram encontrados. Se o marcares mesmo assim, o álbum é incluído e aparece na lista **Por completar**.

O botão **CD extraídos** adiciona a pasta para onde o programa extrai. Se mudares a pasta da coleção, indica aqui a anterior. As somas de verificação e os registos dos teus CD extraídos mudam-se também.

As pastas antigas ficam como estão enquanto não ativares **Eliminar a origem depois de copiar**. Cada cópia é lida de novo e comparada com o original. O que foi para onde fica anotado na coleção, em `PhonoCrate-Protokolle`. Se cancelares, os álbuns concluídos ficam, e uma nova execução continua com o resto.

**Eliminar a origem depois de copiar** arruma as pastas antigas depois de copiar. A caixa está sempre desmarcada no início. O programa compara mais uma vez a música de cada ficheiro com a cópia através da soma de verificação, indica o número, o tamanho e as pastas e pergunta. Os ficheiros convertidos e tudo o que não se pode comparar com segurança ficam. Nunca elimina nada em unidades de rede. Nos discos rígidos os ficheiros vão para a reciclagem; nas pens USB perdem-se definitivamente.

**Músicas soltas:** os ficheiros como `Ace of Base - Cool Summer.mp3`, que não pertencem a um álbum completo, vão para `Ace of Base/Faixas soltas`. Se faltarem etiquetas, o programa tira o artista e o título do nome do ficheiro. Se as etiquetas indicarem um álbum, procura o número de faixa certo no MusicBrainz e coloca a música na pasta do álbum. Se a mesma música já estiver na coleção, conta como duplicada. Só ficam duvidosas as músicas cujo artista ou título não se consegue determinar.

**Formatos:**

| Ficheiro antigo | Na coleção |
|---|---|
| FLAC, MP3 | sem alterações |
| WAV, AIFF, ALAC, APE, WavPack, WMA Lossless | FLAC, verificado bit a bit |
| DSF (DSD) | FLAC com 88,2 kHz e 24 bits |
| M4A, OGG, WMA | sem alterações, ou MP3 se quiseres |
| M4B (audiolivro) | sem alterações, com capítulos |
| AAC | M4A sem nova codificação, ou MP3 se quiseres |
| Opus, Musepack | MP3 |

Manter M4A, OGG e WMA soa melhor, porque cada nova conversão tira qualidade. A conversão é feita pelo programa gratuito ffmpeg. Se faltar, aparece um botão para o transferir. O K-Lite Codec Pack não substitui o ffmpeg: destina-se à reprodução. Os dois funcionam lado a lado. Os ficheiros protegidos (M4P) e formatos raros como DFF são apenas contados na pré-visualização.

Nas cópias FLAC completas, o programa reconhece o CD pela duração das faixas. Se o inserires mais tarde, sabe que já o tens. **Verificar cópia** também funciona com estes álbuns.

## Cópia de segurança da coleção

Mantém atualizada uma cópia de toda a coleção noutro disco. Encontras isto na janela **Coleção**.

1. Escolhe uma pasta no outro disco. Se já tiver outra coisa, o programa propõe a subpasta `Musik-Sicherung`, para que nada se misture.
2. O programa compara e mostra o que é novo, o que mudou e o que desapareceu.
3. **Fazer cópia agora** transfere apenas esses ficheiros e volta a ler cada cópia para a verificar.

Nada é apagado: os ficheiros substituídos e os desaparecidos vão para a pasta `Alte Fassungen` da cópia, ordenados por data. Podes esvaziá-la à mão quando faltar espaço. Se só mudares nomes de ficheiros, o programa muda também os das cópias em vez de as transferir de novo.

Uma cópia cancelada continua no mesmo ponto da próxima vez. Se a coleção não estiver acessível ou estiver vazia, não acontece nada. Se faltarem invulgarmente muitos ficheiros, o programa avisa antes de copiar.

**Cópia automática:** depois de fazeres uma cópia à mão, o programa trata do resto, por predefinição todas as semanas. Em Definições, **Cópia de segurança**, escolhes todos os dias, todas as semanas, todos os meses, ao ligar o disco ou nunca, e a partir de que hora.

- Se o disco não estiver ligado na altura, a cópia é feita assim que o ligares. Se faltar muito tempo, o programa lembra-te.
- O programa tem de estar aberto. Se quiseres, arranca minimizado com o Windows.
- O progresso e o resultado aparecem no topo da janela principal. Só desligues o disco quando a cópia tiver terminado.
- Se faltarem invulgarmente muitos ficheiros na coleção, para e pergunta-te, em vez de os pôr de lado também na cópia.
- Nenhuma cópia começa enquanto um CD é lido.

**Verificar cópia de segurança** lê toda a cópia e compara-a com as somas de verificação em `phonocrate-sicherung.json`. Assim descobrem-se danos no disco. Vale a pena depois da primeira cópia e depois uma ou duas vezes por ano.

## Transferir para um leitor

Atualiza um leitor com memória própria, por exemplo o Bluesound Vault, segundo a coleção. Encontras isto na janela **Coleção**.

- Só são transferidas a música e as capas. Se uma faixa existir em FLAC e MP3, vai só o FLAC, senão cada álbum apareceria duas vezes na biblioteca.
- Da próxima vez só são transferidos os ficheiros novos e alterados. O que retirares da coleção desaparece também do leitor. Isto só vale para os ficheiros que o próprio programa lá pôs. Nos outros nunca toca.
- O programa não guarda versões antigas no leitor. Para isso há a cópia de segurança.

**Como atualizar o Vault:**

1. Leva a música do Vault para a coleção com **Importar música antiga**.
2. Cria de novo a pré-visualização para o Vault. Se agora todos os álbuns disserem «duplicado» e nenhum ficheiro aparecer como ilegível ou não suportado, está tudo incluído.
3. Faz a cópia de segurança da coleção e executa **Verificar cópia de segurança**.
4. Para experimentar, transfere para uma subpasta vazia do Vault e ouve.
5. Só então esvazia a pasta de música do Vault no Explorador do Windows. O programa não o faz por si, de propósito.
6. **Transferir para o leitor** e depois inicia «Reindex music collection» na aplicação BluOS.

Encontras o Vault no Explorador em «Rede» ou pelo seu endereço IP, por exemplo `\\192.168.1.50`. Se o Windows pedir para iniciar sessão, entra como convidado (Guest). Segundo o fabricante, a música está na pasta `Shared` ou `Music`.

## Criar MP3 a partir de FLAC

Marca álbuns ou faixas na coleção e clica em baixo em **Criar MP3**. Os ficheiros MP3 ficam com etiquetas e capa ao lado dos FLAC, que não são alterados. A qualidade define-se em **Definições**, **Saída**. O que já existe em MP3 é ignorado. FLAC com resolução superior à de um CD precisa do ffmpeg.

## Música para pen, cartão de memória, leitor de MP3 ou telemóvel

**Para pen ou telemóvel** copia a música marcada, o resultado da pesquisa, uma lista de reprodução ou toda a coleção.

- **Formato:** Em MP3 funciona em qualquer aparelho. Os MP3 existentes são copiados, tudo o resto é convertido. Caso contrário, os ficheiros são copiados tal como estão.
- **Da próxima vez** o programa só copia o que é novo ou foi alterado. No destino não apaga nada e não mexe em ficheiros que não são dele. O que copiou fica anotado lá em `phonocrate-export.json`.
- **Android:** Se o Windows não mostrar uma letra de unidade para o telemóvel, escolhe uma pasta no PC e arrasta-a depois no Explorador para a pasta «Music» do telemóvel.
- **iPhone e iPod touch:** O mais simples é a aplicação gratuita [VLC](https://apps.apple.com/app/vlc-media-player/id650377962). Copia aqui a música para uma pasta do PC, ativa no VLC, em Rede, a partilha por Wi-Fi, abre no navegador do PC o endereço mostrado e arrasta os ficheiros para a página. Os dois aparelhos têm de estar no mesmo Wi-Fi e o VLC tem de ficar aberto. A música fica depois no VLC, não na aplicação de música da Apple. Os passos estão também na janela, em **iPhone e iPod touch: como fazer**. Para a aplicação de música da Apple, adiciona a pasta no programa da Apple no PC; o iTunes não suporta FLAC.

Ejeta a pen ou o cartão no Windows antes de os retirares. **Transferir para o leitor** é outra coisa: mantém um aparelho como o Bluesound Vault a par de toda a coleção.

## Ouvir no navegador

**Ouvir no navegador** na coleção mostra os teus álbuns no telemóvel, tablet ou iPod, com capas, pesquisa e leitor. Não precisas de nenhuma aplicação. De início está desligado.

- Liga-o na janela e digitaliza o código QR com a aplicação da câmara. Cada código serve para um dispositivo. Depois guarda a página como marcador.
- O PC tem de estar ligado com o PhonoCrate a funcionar, e ambos na mesma rede. Podes remover os dispositivos ligados em qualquer altura. Não podem alterar nem apagar nada.
- O que o navegador não consegue reproduzir é convertido para MP3 durante a reprodução, por isso a primeira faixa começa um pouco mais tarde. Para formatos diferentes de FLAC e MP3 é preciso o ffmpeg.

## Reescrever as etiquetas mais tarde

Cada pasta de álbum contém `cd-info.json` com o Disc ID do MusicBrainz, o ID do FreeDB, o índice do CD e as somas de verificação. O Disc ID está também nas etiquetas.

Com **Reescrever etiquetas** escolhes uma pasta de álbum. O programa procura de novo, também por um artista ou álbum alterado. **Gravar etiquetas** atualiza depois as etiquetas, os nomes de ficheiro, a pasta e a capa. Não precisas do CD. O Mp3tag também pode editar os ficheiros. Se lá lhes mudares o nome, «Reescrever etiquetas» deixa de os encontrar.

## Definições

Todas as definições estão na janela **Definições**. São guardadas em `%APPDATA%\PhonoCrate\einstellungen.json`. Se houver um `einstellungen.json` junto ao EXE, vale esse. Um clique no ponto de interrogação junto a uma definição explica-a em poucas palavras.

**No Explorador:** Um clique direito numa pasta ou em ficheiros de música mostra o menu **PhonoCrate** com **Reproduzir**, **Editar**, **Adicionar à coleção** e **Criar MP3**. No Windows 11 está em «Mostrar mais opções». Desliga-se nas definições e desaparece ao desinstalar.

Marcadores para pastas e nomes de ficheiro:

| Marcador | Significado |
|---|---|
| `{cdnr}` | Número de faixa completo: 01, 02, ou 101, 201 com vários CD |
| `{nr}` | Número de faixa sem número do CD |
| `{titel}`, `{kuenstler}` | Título e artista da faixa |
| `{albumkuenstler}`, `{album}` | Artista e nome do álbum |
| `{jahr}`, `{genre}` | Ano, género |
| `{komponist}` | Compositor ou, se faltar, artista do álbum |
| `{sprecher}` | Narrador de um audiolivro, senão vazio |
| `{cd}`, `{cds}` | Número do CD, quantidade de CD |
| `{cdordner}` | «CD 1» com vários CD, senão vazio |
| `{format}` | FLAC ou MP3 |

Uma barra separa as pastas. Para pastas separadas por formato, usa por exemplo `{format}/{albumkuenstler}/{album} ({jahr})`.

Em **Nomes de ficheiro**, **Álbuns com vários CD**, escolhes se todos os CD ficam numa pasta ou cada um na sua. Numa só pasta, `{cdnr}` põe à frente o número do CD: 101, 102, 201, 202. Com pastas «CD 1» e «CD 2», cada CD começa em 01. Quando mudas, o programa pergunta se deve adaptar os álbuns existentes. Os álbuns com um CD mantêm 01, 02. `{nr}` já está incluído em `{cdnr}`. Com o seletor **Numeração**, no topo da janela principal, escolhes 01 ou 101 à mão, mesmo antes de inserir o CD. Vale até o mudares ou fechares o programa.

Os DVD de bónus não contam. Se faltar o número do CD nos dados, escreve-o na janela principal, em «CD … de …».

## De onde vêm os dados

- MusicBrainz para os dados dos títulos, Cover Art Archive para as capas: ativos, gratuitos, sem registo. Wikidata apenas quando consultas uma grafia.
- GnuDB, o sucessor do freedb: é consultado quando o MusicBrainz não tem a certeza. O serviço exige um endereço de e-mail. Escreve-o em Definições, Dados dos títulos, senão é ignorado.
- Discogs: This application uses Discogs' API but is not affiliated with, sponsored or endorsed by Discogs.
- Biblioteca Nacional Alemã (Deutsche Nationalbibliothek): apenas quando procuras narradores de audiolivros, sem registo. São enviados o autor e o título.
- AcoustID: só se clicares em «Reconhecer pelo som», com a tua própria chave gratuita.
- Base de dados CUETools para comparar somas de verificação: ativa, sem registo. Só é transmitido o índice do CD.

A pasta `Datenschutz` explica que dados são transmitidos (`pt.md`).

## A cópia está sem erros?

Depois da leitura, o programa compara cada faixa com as somas de verificação de outras pessoas:

- **Confirmada (n cópias):** outros leram exatamente os mesmos dados. A cópia está sem erros.
- **Guardada, mas duvidosa:** o resto do CD coincide com outras cópias, esta faixa não. Limpa o CD e insere-o de novo, então só esta faixa volta a ser lida. Fora do modo em série, o CD não é ejetado sozinho.
- **Não confirmada:** a base de dados não conhece esta edição. Isto não indica um erro.

As somas de verificação da tua cópia estão em `cd-info.json` e no registo. Os álbuns já guardados verificam-se sem CD: **Reescrever etiquetas**, escolhe a pasta do álbum, **Verificar cópia**. Só funciona com ficheiros FLAC. Se uma faixa for diferente, o álbum vai para a lista **Por completar**. O programa também relê cada ficheiro FLAC pronto e compara-o com o que veio do CD. Enquanto lê, o PC não entra sozinho em suspensão.

O AccurateRip não está incluído, porque exige uma autorização dos responsáveis.

## Teclado, leitores de ecrã e texto grande

- Tudo funciona sem rato. A tecla Tab vai de campo em campo, as setas servem em listas e separadores, a barra de espaço prime botões e marca caixas.
- Os campos, as listas e as barras de progresso têm nomes para leitores de ecrã como o Narrador do Windows ou o NVDA. As mensagens são lidas assim que aparecem.
- O PhonoCrate segue os temas de contraste do Windows e o tamanho do texto definido no Windows em «Acessibilidade». Um novo tamanho aplica-se depois de reiniciares o programa.

Ainda ninguém o experimentou com um leitor de ecrã. Se usas um, conta-nos no GitHub como corre.

## Se algo não funcionar

Podes selecionar os textos com o rato e copiá-los com Ctrl+C. Em listas, botões e etiquetas, usa o botão direito. **Copiar dados** na janela principal põe na área de transferência tudo sobre o CD inserido.

- A janela fica vazia ou o programa não arranca: envia `start.log`, `fehler.log` e, se existir, `haenger.dmp` de `%APPDATA%\PhonoCrate`. Os ficheiros ficam no teu PC até os enviares.
- Um CD não é reconhecido: clica em **Ler CD** e verifica o campo «Unidade» em Definições, Unidade.
- Duas unidades atrapalham-se ou são lentas: **Testar unidades** nas definições, no separador da unidade, lê primeiro cada uma e depois todas ao mesmo tempo, e diz-te o que compensa. Nada é guardado. Podes copiar o relatório.

## Compilar por ti

O código-fonte está no [GitHub](https://github.com/spoa-app/phonocrate). Com o SDK do .NET 10:

    dotnet test tests/PhonoCrate.Tests
    dotnet test tests/PhonoCrate.App.Tests
    dotnet publish src/PhonoCrate.App -c Release -r win-x64 -o ausgabe

Os testes precisam do ffmpeg.

Bibliotecas usadas: Avalonia (MIT), Microsoft.Data.Sqlite (MIT), SQLite (domínio público), TagLibSharp (LGPL 2.1), libsndfile (LGPL 2.1, contém entre outros LAME, mpg123 e FLAC).

## Licença

Copyright © 2026 SPoA.app. Sob a licença EUPL, versão 1.2 (`LICENSE.txt`, [versões em todas as línguas da UE](https://interoperable-europe.ec.europa.eu/collection/eupl/eupl-text-eupl-12)). As licenças dos componentes usados estão na pasta `Lizenzen`.
