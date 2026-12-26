# Alterações

Esta é uma tradução do CHANGELOG.md (original em inglês) com os mesmos títulos de versão.

## v1.14.175-beta.1 (2026-12-26)

### VFX (beta)
- Crie efeitos de partículas no editor e visualize-os em tempo real.
- Adicione VFX a animações e exporte para Unity ou Godot como quadros em pixels ou partículas do motor.

### Erros conhecidos
- Pode ocorrer um erro ao exportar VFX.

## v1.14.174 (2026-12-24)

### Efeitos pesados não travam mais o app
- Adicionar um efeito lento (como um efeito de script) ou mudar seus valores não deixa mais o app sem responder; a miniatura da lista de arquivos de um documento não salvo é criada em uma thread de trabalho.
- Enquanto um quadro é calculado, a parte dele na barra de efeitos da linha do tempo fica escura e vai se enchendo a partir da esquerda conforme avança.
- A tela de salvamento e exportação tem um botão **Cancelar** (ou Esc). Cancelar um salvamento deixa o arquivo anterior como estava e mantém o documento marcado como modificado.
- Ao salvar, o primeiro quadro que o editor já calculou é usado como miniatura do arquivo, então efeitos pesados não são calculados de novo.
- Um efeito de script pesado mas que termina (como Linhas em redemoinho em uma tela grande e preenchida) não para mais no meio por executar instruções demais: os cálculos da tela, do salvamento e da exportação, que mostram o progresso e podem ser cancelados, permitem 10 vezes mais instruções.

### Configurações de desempenho: memória, cálculo em paralelo e cache em disco
- Preferências tem uma nova aba **Desempenho**. Nenhuma opção muda as imagens resultantes.
- **Reutilizar arrays grandes e devolver a memória sem uso**: efeitos de script reutilizam seus grandes arrays de números em vez de criar outros a cada quadro, e depois de 2 segundos sem calcular o app devolve ao sistema a memória que não usa.
- **Cálculo em paralelo** define quantos quadros e miniaturas são calculados ao mesmo tempo. Automático agora também considera a memória (uma tarefa a cada 2 GB), então computadores com pouca memória calculam menos de cada vez em vez de ficar sem memória.
- **Cache em disco** guarda na pasta temporária os quadros que não cabem mais no orçamento de memória e os lê de volta em vez de recalculá-los. Tem tamanho máximo e um botão para limpar, e é apagado quando o app fecha.

### Outras correções e melhorias
- Em instalações do Windows da época do Gpixel, o navegador perguntava se queria abrir "Gpixel" para links do Chickxel; agora diz Chickxel.

## v1.14.173 (2026-12-24)

### Motores de pincel, acúmulo, modos de mesclagem e curvas de entrada
- Os pincéis têm um **Motor**: Carimbo, Cerdas (pelos que secam), Fita (uma pena chata contínua), Esboço (linhas extras até pontos próximos) e Partículas (faíscas que voam e caem).
- **Acúmulo** escurece as sobreposições conforme o fluxo, e **Aerógrafo** continua borrifando com a caneta parada. Cada pincel pode usar um modo de mesclagem (Multiplicar, Tela, Sobrepor, Adicionar, Escurecer, Clarear, Atrás, Cor) e **Mistura de tinta** arrasta a cor de baixo.
- Texturas podem ser escaladas, giradas e invertidas (linhas giradas viram hachura) ou vir de uma imagem. Um pincel pode carimbar várias formas em ordem ou ao acaso, e o **Pincel duplo** pinta só onde um segundo carimbo se sobrepõe, ou recorta essa área.
- Os **Vínculos de entrada** ligam pressão, velocidade, distância, esmaecimento, direção do traço, aleatório, inclinação ou giro da caneta a tamanho, opacidade, fluxo, ângulo, redondeza, dispersão, matiz, saturação, brilho ou cor secundária por uma curva. Clique na curva pequena para editá-la grande.
- Pacotes de pincéis que usam esses ajustes exigem o app 1.14.173 ou mais recente.

### IA de pincéis e pincéis padrão como recebidos do site
- Oficina › **Pincéis** tem um painel de **IA**: descreva um pincel e a IA define os valores e os refina olhando traços de exemplo.
- Os sete pincéis padrão agora são pincéis oficiais recebidos (ícone de globo), como os do site, e podem ser atualizados. Pincéis padrão sem alterações de versões anteriores são substituídos por eles; **Restaurar pincéis padrão** no gerenciador de recursos traz de volta os excluídos.
- 21 novos pincéis oficiais no site usam os novos motores: cerdas secas, fita de tinta, lápis de esboço, faíscas, aguada, folhas caindo, campo, hachura, retícula de quadrinhos e mais.

### Menus de clique direito nas listas da Oficina
- As listas de pincéis, formas de pincel, conjuntos de caneta de formas e degradês da Oficina, e a lista de conjuntos ao lado da tela ao editar um conjunto, têm menu de clique direito.
- Usar na ferramenta, renomear, duplicar, exportar, publicar, copiar para seus recursos, **Atualizar para a versão mais recente** em recursos do site, mostrar no gerenciador de recursos e excluir.
- Trocar de degradê, forma de pincel ou conjunto na Oficina não pede mais para salvar mudanças que você não fez.

## v1.14.172 (2026-12-22)

### Oficina: pincéis, conjuntos de caneta de formas e degradês
- A aba **Criador IA** agora é **Oficina**, com as páginas **Efeitos**, **Formas de pincel**, **Pincéis**, **Caneta de formas** e **Degradês**.
- **Pincéis**: escolha e edite um pincel e teste-o numa área de teste (pressão e velocidade contam). Também é possível renomear, exportar e publicar; as mudanças são salvas na hora.
- **Caneta de formas**: crie um conjunto a partir da tela, de uma seleção, de uma célula ou de PNGs, reordene ou apague formas, veja a prévia do traço e use na ferramenta ou publique.
- **Degradês**: edite paradas de cor e opacidade, interpolação, espaço de cor e pontilhado vendo uma faixa e amostras de pixel; depois salve, use na ferramenta Gradiente ou publique.
- Ao salvar pela primeira vez algo novo, o botão de publicar daquela página brilha uma vez sugerindo publicar. A ferramenta Pincel ganhou **Criar pincel…** e a linha de forma personalizada **Criar forma de pincel…**, que abrem a Oficina.

### Outras correções e melhorias
- Quando o sistema não consegue abrir a janela de arquivos, o motivo agora é informado em vez de nada acontecer (no Linux, com uma dica sobre o portal da área de trabalho).

## v1.14.171 (2026-12-22)

### Afinar início e fim pode ser desligado
- O grupo Dinâmica da ferramenta Pincel tem a caixa **Afinar início e fim**. Desligada, a espessura segue só a pressão e a velocidade, então soltar apertando forte deixa o fim grosso.
- Ligar de novo restaura os últimos comprimentos de afinamento.

### Assets recebidos não podem ser exportados sem mudanças
- Efeitos, gradientes, conjuntos de carimbos e pincéis recebidos do site ou de um arquivo de pacote não podem ser exportados sem alterações, nem cópias apenas renomeadas. Depois de alterar, você pode exportá-los como seus.
- Ao exportar vários, os recebidos sem mudanças ficam de fora e é informado quantos.

### O chat de IA encontra e usa efeitos e pincéis do site
- Com **Buscar assets no site** ligado (ferramentas disponíveis das configurações de desenho com IA, ligado por padrão), a IA procura um efeito ou pincel do site que combine com o pedido e mostra um cartão acima do campo de texto: prévia, por que combina, **Baixar** / **Não, obrigado** e **Ver no site**.
- Se você baixar, a IA desenha com ele (adiciona o efeito ou pinta traços com o pincel). Esses downloads também contam como downloads e visualizações do asset.
- Ao terminar, aparece o cartão **Gostou do asset?**; **Curtir** curte o asset no site (precisa entrar).
- A IA agora também pinta com seus pincéis (o mesmo motor da ferramenta Pincel).

### Formas, faixas, blocos e gradientes sujos na ferramenta Gradiente
- A ferramenta Gradiente tem novos grupos: **Forma** (linear, refletido, radial, losango, quadrado, ângulo; repetir, repetir espelhado, inverter cores), **Faixas e blocos** (degraus de cor nítidos; uma cor por bloco quadrado), **Sujo** (força, tamanho da mancha, estilo grão/nuvem/arranhão, semente com botão de novo padrão) e **Onde pintar**.
- **Onde pintar** permite pintar só dentro do retângulo arrastado, manter áreas transparentes (pintar só sobre o desenho e manter sua opacidade) e misturar sobre o desenho em vez de substituí-lo.
- **Desligar todos os efeitos** volta a um gradiente linear simples.

### Formas de pincel personalizadas
- O grupo Pincel do Lápis (usado também pelo lápis gradiente, clarear/escurecer, pontilhado, pincel de substituir cor e contornos de formas; não pela Borracha) e o grupo Ponta da ferramenta Pincel têm uma quarta forma, **Personalizado**: escolha uma forma de imagem abaixo e o pincel carimba essa forma no tamanho do pincel. **Usar transparência** decide se as partes semitransparentes pintam mais claro ou por completo.
- **Criar forma** transforma a seleção, a célula atual ou um arquivo PNG em uma forma sua (até 64 px por lado); publique em **Gerenciar formas…** (Gerenciador de recursos › Pincéis) como qualquer asset.
- O site tem uma nova aba de formas de pincel com 12 formas oficiais. Um pincel que usa uma forma personalizada leva a forma junto ao ser compartilhado.
- Vêm 12 formas padrão: estrela, coração, folha, tufo de grama, respingo, nuvem fofa, brilho, cerdas, grão de giz, anel, gota de chuva e floco de neve. A prévia mostra a forma ao lado de traços contínuos horizontal, ondulado e vertical feitos com ela.

### Criador IA: formas de pincel
- A aba **Criador de Efeitos** agora é **Criador IA**, com as páginas **Efeitos** e **Formas de pincel**.
- Em **Formas de pincel**, desenhe uma forma pixel a pixel (botão esquerdo pinta, direito apaga, Opacidade para pixels semitransparentes, até 64 px por lado). Comece pela célula do desenho aberto ou escolha uma forma recebida ou salva para editar.
- Peça ao painel de IA algo como "uma pequena folha de bordo" e a IA desenha a forma e a ajusta olhando um traço de exemplo. Desfazer traz a forma anterior.
- **Salvar** a coloca na lista de formas personalizadas do Lápis e do Pincel; **Usar no Lápis** aplica na hora e **Publicar…** envia ao site.

## v1.14.170 (2026-12-22)

### Ferramenta Pincel com pincéis personalizados
- A nova ferramenta **Pincel** (no espaço do Lápis) pinta com pincéis que você configura: formato da ponta, tamanho, espaçamento e textura (pontos de spray aleatórios ou um padrão Bayer fixo), opacidade e borda suave.
- Os pincéis podem afinar no início e no fim do traço, mudar tamanho e opacidade com a pressão da caneta e tamanho com a velocidade, e variar posição, tamanho, matiz, saturação e brilho. A cor pode ser a primária, a secundária, uma das duas ao acaso ou mudar ao longo do traço.
- Seis pincéis iniciais vêm incluídos. **Gerenciar pincéis…** abre o novo filtro Pincéis do Gerenciador de assets, onde você cria, duplica, renomeia, importa e exporta pincéis (`.chickxel-brush`) e os compartilha com **Publicar online**.
- A loja de assets do site ganhou uma aba Pincéis com 26 pincéis oficiais (os seis iniciais mais caneta nanquim, marcador, giz, carvão, aerógrafo, pontilhados, pincéis de dispersão e outros), cada um com prévia do traço e uma descrição curta.

![Traços com os seis pincéis iniciais](https://1000pro-1997.github.io/Chickxel/assets/changelog/brushes.gif)

### Estabilizador, Preenchimento com laço e Esfumar
- O **Estabilizador** (0–10) suaviza os traços do Lápis, do Pincel, da Borracha e de outras ferramentas de arrastar; a linha alcança quando você para e termina onde você solta.
- **Preenchimento com laço** (no espaço de Preencher) preenche o interior da forma que você arrasta.
- **Esfumar** (no espaço de Clarear/escurecer) funciona como no Photoshop: pega a cor e a arrasta; vai mais longe com mais intensidade e tamanho, e a pressão da caneta reduz a intensidade. **Empurrar pixels** move pixels sem criar cores novas, como liquefazer.

![Esfumando sobre quatro faixas de cor](https://1000pro-1997.github.io/Chickxel/assets/changelog/smudge.gif)

![Preenchimento com laço com os botões esquerdo e direito](https://1000pro-1997.github.io/Chickxel/assets/changelog/lasso-fill.gif)

## v1.14.169 (2026-12-19)

### Pontos de forma e alças no gráfico de animação
- Na visualização de gráfico, pequenos círculos vazados (pontos de forma) aparecem na curva entre as chaves. Arraste um para moldar aquele trecho; segure Shift para mover só em uma direção.
- Clique em uma chave ou ponto de forma para ver suas alças e arraste a ponta para mudar inclinação e comprimento, como no editor de curvas do Unity ou no Blender. Shift mantém o comprimento e Alt move só aquele lado.
- As alças podem ser livres, alinhadas, espelhadas ou (nos pontos de forma) automáticas. O submenu **Alças** da chave também as suaviza, achata ou endireita.
- Clique com o botão direito na curva para **Adicionar ponto de forma aqui** e em um ponto de forma para removê-lo ou redefinir o trecho. A exportação para Unity mantém a forma e a do Godot a converte em uma chave por frame.

### Mais formas de curva e rolagem da linha do tempo
- As formas do menu da chave foram para o submenu **Curva**, com seis novas: entrada, saída e entrada-saída cúbicas, recuo e ultrapassagem, início elástico e início quicando.
- A roda sobre as chaves agora rola na horizontal; Shift+roda rola na vertical, Ctrl (Cmd)+roda amplia os frames e Alt+roda amplia os valores do gráfico.
- Arrastar com o botão do meio move a linha do tempo.

### Imagens vazias não são enviadas
- **Enviar à galeria** para com um aviso quando uma imagem está vazia (todos os pixels transparentes ou de uma só cor, em todos os frames de um GIF), para não publicar por engano uma tela nova intocada.
- **Publicar online** mostra um erro quando a prévia da lista está vazia. Uma prévia animada passa se algum frame mostrar algo.

### Textos em indonésio, vietnamita e tailandês
- As telas em indonésio, vietnamita e tailandês mostram suas traduções; antes apareciam em inglês.

## v1.14.168 (2026-12-07)

### A exportação para Unity reutiliza o que os arquivos de origem já exportam
- Exportar uma animação para Unity não empacota mais outra cópia das imagens que os arquivos .chickxel de origem já exportam: um atlas de camadas PNG sem motor também é usado (mudado para Unity no lugar, mantendo o guid dado pelo Unity), assim como o PNG simples de um documento com uma camada e uma skin.
- Mover um pivô na animação não cria mais uma cópia: o objeto continua usando o sprite de origem e o SpriteRenderer fica num filho Sprite deslocado pela diferença.
- Quando falta algo, uma janela mostra o que acontece com cada arquivo de origem (exportar de novo, mudar para Unity, adicionar camadas e skins, ou criar só quando não há nada para usar) e quais objetos iriam para o atlas da própria animação, com Exportar para as origens destacado.

### Nomes de arquivo em coreano no macOS
- Os arquivos que o Chickxel salva e exporta no macOS usam nomes coreanos compostos, então o Unity e outras ferramentas não mostram mais as letras separadas.
- Salvar de novo um arquivo antigo também corrige o nome e o .meta.

### Nomes de animação e linhas de exportação
- Uma animação nova recebe o nome do documento de origem em vez de "Camada 1", na janela de salvar e nos nomes de exportação; linhas que mantinham o nome padrão seguem o nome do arquivo ao salvar.
- Linhas novas nas listas de exportação de Desenho e Animação começam com "gerar também ao salvar" ligado.

## v1.14.167 (2026-12-07)

### A exportação para Unity usa os sprites dos arquivos de origem
- Exportar uma animação para Unity não empacota mais uma cópia própria das imagens: o prefab e os clipes apontam para os sprites de camada que os arquivos .chickxel de origem exportam. Se estiverem faltando ou desatualizados, o app pergunta se deve adicionar uma exportação para Unity aos arquivos de origem (com todas as skins e Sprite Libraries quando houver skins) e a salva lá. Imagens não encontradas continuam indo para o atlas próprio da animação.

### Exportações de animação suaves
- As exportações para GIF, APNG, PNG, MP4 e nova aba desenham entre as chaves como a reprodução Suave do palco (cerca de 50 quadros por segundo). Desligue Desenhar entre as chaves para ter uma imagem por quadro da cena. A janela de exportação agora tem as configurações de imagem (escala, bordas suaves, desenhar entre as chaves), e a prévia dela é reproduzida da mesma forma.

### Zoom e deslocamento nas prévias
- Role sobre a prévia de desenho ou a prévia da animação para dar zoom em torno do mouse, e arraste com qualquer botão do mouse para deslocar. O botão de zoom passa a mostrar Manual; escolher Ajustar ou um múltiplo recentraliza. Um clique sem arrastar ainda abre a janela grande (esquerdo) ou o menu (direito).

### Prévia da animação sempre em reprodução
- Um painel Pré-visualização acima do inspetor na aba Animação é reproduzido sempre, separado da barra de reprodução: desenha como o palco (mesmos pixels, efeitos e ajuste Suave) e tem os mesmos botões da prévia de desenho: reproduzir/pausar com ajustes de repetição, FPS, zoom e fundo. Escolha qual animação ele mostra; role para dar zoom e arraste para deslocar (o botão de zoom mostra Manual, e escolher Ajustar ou um múltiplo recentraliza). Com Fundo de referência ligado, a prévia mostra essa imagem no mesmo lugar que no palco, com a cor de fundo escolhida ao redor. Recolha o painel ou mostre-o ao lado do palco com o botão de divisão na ponta direita da barra de abas de arquivos (ou na barra de título dele), dividindo o palco ao meio.

## v1.14.166 (2026-12-06)

### As miniaturas da lista de arquivos acompanham as edições na hora
- A lista de arquivos mostra a imagem atual do documento aberto logo após cada edição, inclusive as feitas pela IA via MCP, e não só ao trocar de aba.
- Um arquivo alterado no disco não mantém mais a miniatura antiga até o app ser reiniciado.

### Mais formas 3D: prismas, pirâmides de n lados, sólidos platônicos, cápsulas, canos e arredondamento
- As formas 3D do Pixel para 3D ganham Prisma, Sólido platônico, Cápsula e Cano. Prismas e pirâmides aceitam de 3 a 12 lados (triangular, pentagonal, hexagonal e assim por diante).
- Sólido platônico cria um tetraedro, octaedro, dodecaedro ou icosaedro que preenche a caixa da forma.
- Arredondamento arredonda todas as arestas de uma caixa ou as arestas laterais de um prisma; um prisma de 4 lados virado para a frente vira um retângulo arredondado.
- Cano é um cilindro oco cuja espessura de parede é definida em Tubo.

### Chat de IA com chaves de API, Ollama, OpenRouter, Grok e DeepSeek (beta)
- Claude, Codex e Gemini também podem funcionar com uma chave de API em vez de login: cole a chave na tela de login; ela fica salva só neste computador e é passada para a CLI.
- Novas IAs na lista do chat falam direto com suas APIs, sem CLI: OpenRouter, Grok (xAI) e DeepSeek com uma chave de API, e Ollama com modelos rodando neste computador.
- Elas usam as mesmas ferramentas do editor que as outras IAs; modelos que lidam mal com ferramentas podem não ir longe. O DeepSeek não consegue ver imagens.
- Chaves salvas podem ser removidas em Status da IA e em Preferências.
- Quando pedem para criar ou organizar arquivos, a IA (chat e conexões externas) agora busca um único projeto Chickxel organizado: sequências como quadros com tags e variantes do mesmo tamanho (tiles, armas, monstros) como skins de uma camada.

### A IA pode animar: camadas de objeto 3D e a aba Animação
- A IA (chat e Conexão de IA externa) pode girar, mover e escalar camadas de objeto 3D por quadro, preencher giros suaves entre duas chaves, mover o pivô e adicionar arquivos de modelo 3D como novas camadas 3D.
- A IA pode trabalhar na aba Animação: adicionar imagens, abrir documentos (camadas 3D viram objetos 3D) ou objetos de grupo vazios, alterá-los, definir e apagar várias chaves de uma vez com suavização, mudar as configurações da cena, ver quadros renderizados e transformar o resultado em uma nova aba.
- A IA pode reunir arquivos de imagem separados em um documento como skins de uma camada (uma skin por arquivo): imagens soltas viram um quadro, sprite sheets são cortadas em quadros (grade detectada automaticamente, ou um tamanho ou número de células informado) e arquivos animados mantêm seus quadros. O canvas cresce e quadros são adicionados conforme necessário.
- Dois novos grupos de ferramentas nas configurações de ferramentas da IA, camadas de objeto 3D e aba Animação, podem ser desativados como os outros. Cada alteração da IA na aba Animação é um passo de desfazer lá.

### Indonésio, vietnamita e tailandês
- O app agora pode ser exibido em indonésio, vietnamita e tailandês, ficando com os mesmos 14 idiomas do site. Escolha um em Preferências > Geral > Idioma.
- Efeitos feitos pela IA também são traduzidos para esses idiomas, e a lista de idiomas do efeito mostra o português como `pt-BR`, o código que o app usa, então uma tradução para português aparece como concluída.

### Selecionar, arrastar e apagar vários objetos de animação
- Na lista Objetos, Ctrl+clique adiciona ou remove um objeto e Shift+clique seleciona um intervalo; arraste ou apague todos juntos.
- Apagar um pai agora apaga também os filhos, em vez de subi-los um nível.
- Pressionar uma linha de novo logo depois de selecioná-la inicia um arraste em vez de renomear; dê um clique duplo e solte para renomear.

### Várias animações, como andar e atacar, em um arquivo de animação
- Escolha e adicione animações no início da barra de reprodução da aba Animação, como os clipes de animação do Unity. Objetos e hierarquia são compartilhados; só as chaves mudam por animação.
- O menu dela duplica, renomeia, reordena e apaga animações e define se cada uma repete em engines de jogo. Tudo é salvo em um arquivo `.chickxel-anim`.
- A exportação para Unity grava um clipe por animação como estados do Animator Controller; a exportação para Godot coloca cada uma no AnimationPlayer. A primeira da lista toca por padrão.
- Arrastar um documento aberto para o palco agora coloca o centro dele sob o mouse, igual a arrastar um arquivo.

### Ligar e desligar objetos de animação com uma caixa de seleção, com chaves por quadro
- Cada linha da lista Objetos agora começa com uma caixa de seleção, como ligar ou desligar um GameObject no Unity. Desmarcar oculta o objeto e seus filhos.
- Mudar a caixa define uma chave no quadro atual, então objetos podem aparecer e sumir durante uma animação. A linha do tempo mostra isso como uma linha Visível que muda exatamente nas chaves.
- A exportação para Unity grava isso como uma curva de GameObject ativo (m_IsActive); a exportação para Godot, como uma trilha visible.

### Exportação de animação (GIF, APNG, PNG, MP4), agrupada na lista de arquivos, e envio à galeria
- Exportar… na parte de baixo da aba Animação grava cada animação como GIF, APNG, PNG por quadro ou MP4 (precisa de ffmpeg). Os arquivos se chamam `{nome do arquivo}@{animação}` e ficam ao lado do arquivo de animação por padrão.
- Arquivos `.chickxel-anim` agora aparecem na lista de arquivos com uma miniatura do primeiro quadro, com os arquivos exportados agrupados abaixo. Clicar em um abre na aba Animação (Arquivo > Abrir também funciona).
- Enviar à galeria com a aba Animação visível renderiza a animação selecionada e a envia como GIF ou PNG.

### Escolher skins para objetos de animação
- Camadas com skins agora mostram o nome da skin atual à direita da linha na lista Objetos; clique para trocar por outra skin.
- Todas as skins vêm com o mesmo tamanho e pivô, então trocar mantém o objeto no lugar, e elas são salvas no arquivo de animação.

### Clique duplo na lista de arquivos da aba Animação abre o arquivo em Desenhar
- Clicar duas vezes em uma imagem na lista de arquivos da aba Animação agora muda para a tela Desenhar e a abre. Para adicioná-la como objeto, arraste-a para o palco ou use Adicionar imagem.
- Arquivos de animação (.chickxel-anim) continuam abrindo na aba Animação com clique duplo.

### Recolher o painel de arquivos da aba Animação
- O botão de pasta no topo da barra de ferramentas da aba Animação recolhe e expande o painel Arquivos e Documentos abertos à esquerda, como o painel de arquivos da tela Desenhar. Ele continua recolhido na próxima vez.

### Copiar, recortar e colar objetos de animação
- Na lista Objetos, Ctrl+C, Ctrl+X e Ctrl+V copiam e colam os objetos selecionados junto com os filhos (também no menu do botão direito). Eles também podem ser colados em outro arquivo de animação.
- Duplicar (Ctrl+D) agora copia os filhos também e funciona em vários objetos selecionados de uma vez.
- Os quadros-chave selecionados podem ser copiados (Ctrl+C), recortados (Ctrl+X) e colados (Ctrl+V) no quadro atual, com o mesmo espaçamento, valores e curvas; chaves de um só objeto são coladas no objeto selecionado. Também no menu de clique direito das chaves.

### Editar em Desenhar para objetos de animação
- Clique com o botão direito em um objeto e escolha Editar em Desenhar para mudar para a tela Desenhar, abrir o arquivo ou documento aberto de onde ele veio e selecionar a camada com o mesmo nome.
- Se a origem não for encontrada, a imagem abre como uma nova aba de documento.

### A reprodução de imagens na Animação começa na primeira tag e se mantém ao apagar chaves
- Um documento com tags adicionado à aba Animação agora toca só a primeira tag no começo. Sem tags, toca todos os quadros como antes.
- Apagar todas as chaves de reprodução no grupo Animação do inspetor agora mantém o que estava tocando (tag, quadro, intervalo, repetição e velocidade), do mesmo jeito que apagar chaves de posição mantém a posição.

### Uma janela de exportação para animações (Ctrl+E)
- Na aba Animação, Ctrl+E ou Exportar… na parte de baixo escolhe GIF, APNG, PNG por quadro, MP4, Unity ou Godot em uma única janela. Os botões separados de Unity e Godot foram para dentro dela.

### Botão Animações no painel de importação da Animação
- O painel de importação à esquerda da aba Animação tem um novo botão Animações que mostra só arquivos de animação (.chickxel-anim). Clique duas vezes em um para abri-lo.

### Efeitos do pai ficam iguais na Animação e em Desenhar
- Um efeito em uma camada pai definido como Combinado com filhas (um contorno em volta de um personagem, por exemplo) é dividido entre as partes ao ir para a Animação, como se cada parte tivesse sido desenhada com ele: um pixel que o efeito mudou vai para a parte desenhada ali, e um pixel novo em volta da imagem (contorno, sombra) vai para a parte mais próxima. O personagem fica igual a Desenhar, e girar uma parte leva junto a parte dela do contorno.
- Aplicar permanentemente agora funciona também para efeitos Combinado com filhas. Os pixels alterados são divididos entre as camadas filhas do mesmo jeito (as partes crescem para caber).
- A opacidade da camada vem como opacidade do objeto em vez de ficar embutida na imagem, então um pai também esmaece os filhos.

### Efeitos de animação: rastro de corte
- Um novo botão de efeitos abaixo do botão de arquivos na barra de ferramentas da Animação abre a lista Efeitos de animação na coluna da esquerda, como a lista de efeitos de Desenhar: sozinha ela preenche a coluna; junto com os arquivos, os dois dividem a coluna em cima e embaixo. Cada efeito mostra uma prévia animada, e há uma caixa de busca. Arraste um efeito para a linha de um objeto na linha do tempo (ele começa naquele quadro) ou para um objeto no palco; clique duplo adiciona ao objeto selecionado.
- Rastro de corte desenha uma meia-lua por onde uma arma passou. Por padrão é desenhado suave na resolução da tela: uma borda externa brilhante e um interior translúcido que desaparecem. Com Pintar em pixels da imagem o mesmo visual vira pixel art na grade de pixels da imagem: o brilho de cada pixel vira um de três tons (borda, luz, cor da faixa) e o interior translúcido mantém três níveis de opacidade (35, 65, 100%), sem pixels soltos. A cor da faixa pode ser uma cor sólida ou um degradê, como as cores de efeito de Desenhar: um degradê vai da cabeça do rastro até a cauda ou, como uma cor que muda com o tempo, muda enquanto o efeito toca: a borda mais nova é brilhante, as partes mais antigas afinam, recebem dither e somem alguns quadros depois do fim do efeito. A ponta é o pixel mais distante do pivô do objeto, então coloque o pivô no cabo.
- A IA pode gerenciar as animações da aba Animação (criar, selecionar, renomear, repetição, apagar) e coloca um movimento diferente em uma animação própria com nome em vez de adicionar chaves depois da atual.
- Janela do chat de IA: quando a janela é estreita, os botões Imagem, Anexar canvas, Bloco de esboço e Só o arquivo atual encolhem (os ícones ficam, os nomes são encurtados; passar o mouse mostra o nome completo e a descrição), e Enviar fica sempre totalmente visível.
- A aba Animação não é mais marcada como beta; os Efeitos de animação passam a ser marcados como beta.
- Os efeitos aparecem como barras na linha do tempo: arraste para mover, arraste as pontas para alongar, clique com o botão direito ou Delete para remover. As configurações do efeito (quadros, cores, comprimento do rastro, início da faixa, dither, na frente) aparecem no topo do inspetor. Cada animação guarda seus próprios efeitos, e eles são desenhados nas exportações de GIF, vídeo e imagem.

### Linha do tempo da animação: linha Tudo e marcas de chave
- A linha de cima da linha do tempo, Tudo, reúne as chaves de todos os objetos por quadro. Clique em uma chave ali para selecionar (e arrastar) todas as chaves daquele quadro, ou clique no nome para selecionar todas as chaves.
- Quadros que têm alguma chave ganham uma pequena marca abaixo dos números de quadro.

### A Animação reabre onde você parou
- Arquivos de animação abrem em abas acima do palco, como documentos em Desenhar. Novo e Abrir adicionam uma aba, e cada aba mantém seu próprio desfazer, seleção e quadro.
- Os arquivos de animação que estavam abertos na aba Animação abrem de novo na próxima vez que você iniciar o Chickxel, com a mesma aba escolhida.
- Fundo de referência e os botões de snap foram para a barra superior, ao lado do botão de IA (eles ficam acima do palco quando a Animação está na própria janela).
- Abrir um arquivo de animação traz na hora as mudanças dos documentos vinculados (novos efeitos e assim por diante), em vez de só depois de passar por Desenhar.

### Efeitos adicionados a uma camada com filhas cobrem as filhas também
- Um efeito adicionado a uma camada que tem filhas (um personagem, por exemplo) agora se aplica desde o início à imagem combinada com as filhas, então um contorno no pai envolve o personagem inteiro.
- As configurações do efeito em Config. da ferramenta agora têm Aplicar a (Só esta layer · Combinado com filhas), para trocar sem abrir a janela Efeitos.

### As configurações do efeito escolhido na linha do tempo aparecem acima das configurações da ferramenta
- Escolher um efeito na linha do tempo agora mostra as configurações dele no topo do painel Config. da ferramenta, sem precisar rolar para baixo para encontrá-las.

### Objetos de animação continuam ligados ao documento de onde vieram
- Mudar a imagem ou o pivô de uma camada em Desenhar agora aparece na hora nos objetos de animação tirados daquele documento (sem precisar arrastá-lo de novo). Um pivô movido mantém a imagem onde está.
- Mudar um pivô na Animação muda também o pivô daquela camada (um documento que não está aberto é aberto em uma aba de Desenhar; você mesmo o salva).

### A exportação de animação usa uma lista de exportação, como Desenhar
- A janela Exportar da animação (Ctrl+E) agora é como a de Desenhar: a lista de exportação à esquerda, formato, nome, local e animações no meio e uma prévia tocando à direita.
- A lista é salva no arquivo de animação, e as linhas com a caixa marcada são refeitas toda vez que você salva (Ctrl+S).

### Destacar a linha do tempo da animação em uma janela própria
- O botão Destacar na ponta direita da barra de reprodução da Animação move a barra de reprodução e a linha do tempo para uma janela própria, para você deixá-las grandes (o palco ocupa todo o painel central). Feche a janela para devolvê-las.

### Prévias de skins também na aba Animação
- O chip de skin de um objeto de animação agora abre o mesmo menu que o chip de skin da linha do tempo. Com Mostrar como prévias ligado, cada skin é um cartão com imagem para escolher (os dois compartilham a configuração).

### Botões respondem ao primeiro clique com uma lista suspensa aberta
- Com uma lista suspensa ou uma lista de sugestões de nome aberta, clicar em outro botão fechava a lista mas não fazia mais nada, então era preciso um segundo clique. Agora o clique fecha a lista e pressiona o botão.
- A mesma correção vale para o balão de tempos da aba Animação, o balão de imagem do chat de IA e os menus de tile e autotile no painel de tilesets.

### Adicionar uma imagem pelo chat de IA ou pelo Pixelizar muda para a aba Desenhar
- Adicionar como nova camada no chat de IA e Aplicar no Pixelizar agora mudam para a aba Desenhar quando outra aba está à mostra, então o modo de transformação da imagem adicionada aparece na tela na hora.
- Quando nada está aberto, a imagem abre do mesmo jeito como um novo documento na aba Desenhar.

### Nomes completos das tags ao passar o mouse na linha do tempo
- Quando o nome de uma tag não cabe na caixa da faixa de tags da linha do tempo, passar o mouse sobre a tag mostra o nome inteiro em uma dica.
- Nomes que cabem não mostram dica, e pressionar a tag a esconde até o mouse se mover de novo.

### A reprodução repete os quadros selecionados
- Com dois ou mais cabeçalhos de quadro selecionados na linha do tempo (arrastar, Shift+clique ou Ctrl+clique), a reprodução repete só esses quadros; quadros que não são vizinhos tocam em ordem.
- Uma tag selecionada continua tendo prioridade, com sua direção e a configuração de tocar uma vez. Selecionar cels ou camadas, ou um só quadro, volta a tocar todos os quadros.
- Mudar a seleção durante a reprodução atualiza a repetição na hora.

### Configurações de reprodução da prévia: tocar uma vez, um número fixo, pausa no fim
- A seta ao lado do botão de reproduzir da prévia abre as configurações de reprodução. O padrão continua sendo repetir sem parar.
- Reproduzir uma vez toca uma passada a partir do primeiro quadro a cada clique e para; Número fixo toca essa quantidade de passadas.
- Pausa (ms) em Depois do último quadro mostra o último quadro por esse tempo a mais antes de voltar ao início. As configurações são salvas com o app.

## v1.14.165 (2026-12-05)

### Efeitos de script podem girar e escalar camadas de objeto 3D
- Um efeito de script pode declarar `transform(t, ctx, s)` para mudar a rotação, a escala e a posição de uma camada de objeto 3D a cada quadro; o modelo é redesenhado nessa pose antes dos outros efeitos, então um objeto 3D que gira ou pulsa não precisa de chaves.
- Em outras camadas o mesmo efeito trata a imagem como um cartão plano: escala X/Y e rotação são aplicadas em torno do pivô (girar em Y estreita e espelha a imagem), e posição e escala Z são ignoradas.
- Um efeito com `transform` não precisa de `render` e sempre recebe a tag `3d` ao ser publicado. O guia de efeitos da IA e o preenchimento automático de código conhecem a nova função.
- As prévias de um efeito com `transform` (Criador de Efeitos, caixa de efeitos, pacotes) giram um pintinho 3D: o pintinho da prévia sem o contorno marrom, arredondado e tão profundo quanto largo, para que os lados apareçam ao girar.

### Alças de escala no modo de transformação
- A transformação de célula e Transformar layer inteira agora mostram as mesmas alças da ferramenta de escala do palco de animação no lugar do marcador do centro de rotação: quadrados nas pontas da barra X vermelha e da barra Y verde, e um quadrado branco no meio.
- Arraste o quadrado X ou Y para escalar só esse eixo (com Shift, os dois), ou o quadrado do meio para escalar por igual.
- Mova o centro de rotação arrastando o quadrado do meio com Alt; clique duas vezes no quadrado do meio para restaurá-lo.

### Mudar o tamanho do canvas de uma camada 3D mantém o tamanho do objeto
- Com uma camada de objeto 3D selecionada, mudar sua área com Tamanho do canvas (Ctrl+Alt+C) agora funciona como nas outras camadas.
- Aumentar ou diminuir só a margem mantém o tamanho em pixels e a posição do objeto; esticar ou encolher também a imagem aumenta ou diminui o objeto na mesma medida.
- Antes, aumentar a área fazia o modelo crescer junto.

### Efeitos da IA sempre vêm em todos os idiomas do app
- Quando a IA cria ou edita um efeito, agora sempre adiciona o nome, a descrição e os nomes das configurações em todos os idiomas do app, não só em inglês.
- Os efeitos, conjuntos de canetas de forma e gradientes embutidos, e os pacotes oficiais da loja online, agora mostram nomes, descrições e nomes de configurações em todos os idiomas do app.
- Quando a IA escreve ou verifica um efeito, ela é informada dos idiomas que ainda faltam, e a verificação falha até que todos os idiomas do app estejam preenchidos.

### Efeitos de seguir caminho funcionam em camadas 3D e de partes
- Em uma camada de partes ou de objeto 3D, um efeito que lê outra camada (como seguir um caminho) agora vê e desenha na tela inteira como em uma camada comum, em vez de só na área da camada mais a margem.

### O inspetor de animação mostra valores locais ou globais
- Os grupos Posição, Rotação e Escala e opacidade do inspetor de animação têm no topo um botão Local/Global. Global mostra e edita os valores no espaço da cena, incluindo posição, rotação, escala e opacidade do pai; Local mostra os valores relativos ao pai como antes.
- As chaves continuam guardando valores relativos ao pai. Com um pai girado, editar um eixo global pode mudar também os outros eixos locais.
- A caixa de valor a somar e o botão de somar ao lado de cada valor de posição e rotação foram removidos.

### Novas animações começam sem perspectiva
- Uma nova cena de animação começa com a Perspectiva da câmera desligada, então Z só define a ordem de desenho. Ligue-a no grupo Cena.
- Animações salvas mantêm a configuração com que foram salvas.

### Botões de exportação para Unity e Godot na barra inferior
- Para Unity… e Para Godot… agora ficam na ponta direita da barra inferior da animação, em vez de num grupo próprio do inspetor.
- Passe o mouse sobre qualquer um dos botões para ver o que a exportação inclui.

### Renderizar em imagem mantém os pixels 1:1
- Novas animações renderizam na escala 1, então uma imagem na escala 1 sai no seu tamanho de pixel original. A escala 4 era o padrão antigo.
- Imagens não giradas caem em pixels inteiros ao renderizar, então uma imagem colocada entre pixels não fica mais borrada nem aumenta o resultado em um pixel.
- Suavizar bordas agora fica desligado em novas animações, então as imagens renderizadas mantêm pixels nítidos sem bordas semitransparentes.

## v1.14.164 (2026-12-04)

### Janelas de arquivo do macOS seguem o idioma do app
- As janelas de abrir e salvar no macOS (botões, barra lateral) agora aparecem no idioma escolhido nas configurações, em vez de sempre em coreano.
- Mudar o idioma nas configurações também muda essas janelas depois que o app reinicia. Datas e números dentro delas continuam seguindo a região do sistema.

### Camadas 3D giram em 3D na Animação
- Na Animação, um objeto trazido de uma camada 3D gira o modelo quando você o rotaciona em X, Y ou Z, em vez de inclinar uma imagem plana. Com rotação zero, ele mostra a imagem do documento como antes.
- Animações salvas mantêm o modelo, e as exportações para Unity e Godot gravam o modelo girando em uma imagem por quadro.
- As linhas de camadas 3D ficam tingidas de roxo na linha do tempo e na hierarquia da Animação, e o ícone de cubo é roxo.
- A rotação Y gira o modelo no lugar em torno do eixo vertical do mundo, então um modelo visto de cima gira como um prato giratório em vez de inclinar. X gira em torno do eixo horizontal da tela e Z dentro da tela.

### Tutoriais 3D batem com as telas atuais
- Os tutoriais "Transformar 3D em pixel art" e "Criar 3D a partir de pixels" nomeiam o botão de conversão exatamente como aparece na tela (como "Converter em pixels 2D").
- Em "Criar 3D a partir de pixels", o passo "Ajustes 3D detalhados…" agora explica que ele envia o modelo para a aba do modelo 3D para escolher o ângulo, a luz e os quadros, e um novo passo mostra "3D original" e o modo de luz.
- O passo de aparência do modelo 3D também apresenta o modo de luz, o pontilhado, o deslocamento de matiz e o clarear bordas convexas.

### Correções de texto do 3D
- O botão "Ajustes 3D detalhados…" em Criar 3D a partir de pixels não fica mais cortado nas traduções.
- A dica de Deslocar matiz agora diz que as sombras vão para o roxo, como de fato acontece.
- Pontilhado, Estável, Deslocar matiz, Clarear bordas convexas, Remover linhas de um frame e a pergunta de reverter efeito embutido estão traduzidos em todos os idiomas.

### Correções de camada 3D e 3D na animação
- Na Animação, um objeto 3D girado mantém os efeitos da sua camada naquele quadro. Antes, girá-lo descartava os efeitos.
- Nas exportações para Unity e Godot, os filhos de um objeto 3D que gira também giram com ele no motor.
- Copiar quadros inteiros em que uma célula 3D foi apagada e colá-los mantém o objeto oculto ali, e traz junto a posição, rotação e escala daquele quadro.
- Mesclar documentos faz as camadas 3D com "Luz compartilhada do documento" compartilharem uma só luz.
- "Sem luz" não adiciona mais reflexo do céu a materiais translúcidos brilhantes.

### Alças de objeto 3D como na prévia 3D e no palco de animação
- Girar 3D usa as mesmas alças da prévia do modelo 3D: os anéis X e Y giram com o modelo; arraste o anel Y para os lados, o anel X para cima ou para baixo, o anel Z externo em volta, ou fora dos anéis para girar livremente. Clique na ponta de um eixo no canto inferior esquerdo para ver daquele lado, e arraste o sol ou a barra Frente–Trás para mover a luz da camada.
- Mover 3D mostra setas de eixo como no palco de animação: arraste a seta X (vermelha), Y (verde) ou Z (azul) para mover só nesse eixo, ou o quadrado central para mover no plano da tela.
- Segurar Shift ao arrastar o quadrado central de Mover 3D, Pivô 3D ou da ferramenta Mover do canvas mantém o movimento no eixo mais próximo do arraste.
- As alças ficam amarelas sob o ponteiro e mantêm o mesmo tamanho em qualquer zoom.

### Pixels fora do canvas aparecem igual para todas as camadas
- Com uma parte ou camada 3D selecionada, as partes de todas as camadas visíveis (inclusive filhas) que ficam fora do canvas agora aparecem conforme a configuração de visualização fora do canvas, como quando uma camada normal ou grupo está selecionado. Antes, as outras camadas eram cortadas na borda do canvas.
- Os próprios pixels da parte selecionada fora do canvas seguem a mesma configuração, em vez de aparecer com intensidade total.

### Copiar e limpar quadros de camada 3D
- Copiar o quadro de uma camada 3D e colá-lo em outro quadro copia sua posição, rotação e escala em vez de mostrar um erro. Colar em outra camada 3D a redesenha com o modelo dessa camada.
- Excluir a célula de uma camada 3D oculta o objeto só naquele quadro. Girar o objeto nesse quadro, ou colar uma célula 3D ali, o mostra de novo; mudar o modelo ou outros quadros o mantém oculto.

### Camadas 3D continuam 3D após o salvamento automático
- O salvamento automático não descarta mais os modelos das camadas 3D. Antes, reabrir um arquivo salvo automaticamente mostrava as camadas 3D como camadas de pixels comuns e perdia a posição, rotação e escala de cada quadro.

### Paleta aberta em Pixel para 3D
- Pixel para 3D sempre abre com a coluna da paleta visível, mesmo que ela tenha sido recolhida da última vez. A coluna esquerda continua lembrando se estava recolhida.

### Ferramentas mudam na hora quando uma camada 3D vira camada de pixels
- Converter uma camada 3D em camada de pixels (ou desfazer isso) agora muda a barra de ferramentas e as configurações da ferramenta para as ferramentas dessa camada na hora, em vez de manter as configurações das ferramentas 3D até você escolher outra camada.

### Luz compartilhada e modo sem luz para camadas 3D
- O modo de luz (Luz desta camada, Luz compartilhada do documento ou Sem luz (cores originais)) está nas configurações da ferramenta de objeto 3D, no grupo Iluminação do modelo 3D e em Pixel para 3D. O modo escolhido ali vai para a camada quando você a adiciona ou aplica.
- Camadas na luz compartilhada usam uma só direção e brilho da luz; mudá-la em uma camada redesenha todas em um único passo de desfazer.
- Sem luz desenha as cores originais do material e da textura sem sombreamento, e as alças do sol de Girar 3D ficam ocultas.

### Escolha quais quadros uma edição 3D muda
- As configurações da ferramenta de objeto 3D começam com Aplicar a: Só este quadro, Todos os quadros, Deste quadro até o fim ou Do início até este quadro.
- Digitar um número de posição, rotação ou escala coloca só esse valor nesses quadros; Redefinir e Do quadro anterior também se aplicam a eles.
- Arrastar com as ferramentas Mover 3D, Girar 3D e Escalar 3D soma a mesma quantidade a cada um desses quadros, então o movimento entre quadros é mantido.

### Prévia de forma para formas de Pixel para 3D
- Ao lado de Direção nas configurações de forma 3D, uma pequena imagem mostra a forma escolhida em ângulo com uma seta amarela indicando sua direção (tracejada quando aponta para longe). Ela acompanha a forma, a direção, o tamanho da ponta e a espessura do tubo.

### Escala 3D por eixo e pivô móvel
- Escalar 3D tem alças X, Y e Z que esticam ao longo dos eixos do próprio modelo; o quadrado central continua escalando por igual. As configurações da ferramenta mostram Escala X, Y e Z.
- A nova ferramenta Pivô 3D e os números Pivô X, Y, Z movem o ponto em torno do qual o objeto gira e escala; o objeto fica onde está.
- As linhas Posição, Rotação, Escala e Pivô agora cabem no painel de configurações da ferramenta.

### Um só conjunto de alças de transformação em todo lugar
- A ferramenta Mover no canvas mostra as mesmas setas X e Y e o quadrado central de Mover 3D e do palco de animação; arraste uma seta para mover só nesse eixo, ou segure Shift para ficar no eixo em que mais se moveu.
- O palco de animação também usa as mesmas alças, e sua ferramenta Pivô agora tem setas de eixo.
- A rotação 3D funciona igual na prévia 3D (Importar modelo 3D, Pixel para 3D) e nas camadas 3D: os mesmos anéis X, Y, Z coloridos, arrastar fora dos anéis gira como um prato giratório e Shift gira em passos de 15°.
- Mover um objeto 3D (vista ortográfica) agora o desloca em pixels inteiros, então sua forma em pixels continua a mesma onde quer que você o coloque, em vez de mudar com posições fracionárias.
- Um objeto 3D movido além da sua camada não é mais cortado: a camada cresce para caber, e a parte fora do canvas aparece como as imagens de outras camadas fora do canvas.

### Idioma de interface e guia em turco
- O turco agora vem incluído no aplicativo. Escolha Türkçe em Preferências > Geral > Idioma da interface e reinicie; um computador configurado em turco inicia em turco.
- O guia do app (F1) e o site (páginas inicial, de download e do guia) também estão em turco.

### Correção de Pixel para 3D
- Os modelos de Pixel para 3D têm bordas e cantos quadrados nítidos, também com linhas retas: só inclinações reais e formas redondas ficam anguladas ou suaves, e faces planas não são mais chanfradas nas bordas.
- Os modelos de Pixel para 3D usam muito menos vértices: áreas planas de uma só cor viram uma única face grande (também nos arquivos 3D salvos).
- Uma linha reta pouco inclinada ao longo da borda de uma forma preenchida não deixa mais pequenos buracos na face ao lado da inclinação.
- A lista de faces mostra primeiro as seis faces principais (Frente, Trás, Esquerda, Direita, Topo, Base); camadas ocultas e faces internas vêm abaixo.
- As configurações na aba do modelo 3D podem ser desfeitas e refeitas (Ctrl+Z, Ctrl+Shift+Z ou Ctrl+Y, e Editar > Desfazer enquanto a aba estiver visível).
- Editar > Desfazer e Refazer agem só na aba que você está vendo: em Pixel para 3D, Modelo 3D e Animação eles desfazem nessa aba, e nunca no desenho oculto.
- A aba do modelo 3D tem os mesmos botões de Pixel para 3D: Salvar como arquivo 3D…, Adicionar como camada 3D e Adicionar como pixels. Importar agora se chama Converter em pixels 2D.
- A IA do Effect Maker agora traduz o nome, a descrição e os nomes das configurações de um efeito para todos os idiomas do app quando possível.
- Botões renomeados: Exportar como pixels agora é Adicionar como pixels, Adicionar como camada agora é Adicionar como camada 3D (também na janela do modelo 3D), e Renderizar em 3D agora é Ajustes 3D detalhados.
- Só cor tem uma seta com Pintar também: Só esta face, Faces vizinhas também (a pintura contorna as bordas), Face oposta também ou Todas as faces que passam aqui.
- Nova opção 3D original ao lado de Mostrar face: a prévia 3D mostra a forma 3D suave antes de virar pixels.

## v1.14.163 (2026-12-04)

### Mais formas de ajustar 3D para pixels
- Importar modelo 3D tem novas opções, todas desligadas no início: "Dither" e "Steady" ao lado de Níveis de sombreamento, "Hue shift", "Light convex edges" e "Drop one-frame lines".
- Dither mistura níveis de sombra vizinhos num xadrez 4×4; Hue shift puxa as sombras para o roxo e as áreas iluminadas para o amarelo, como as rampas de cor da pixel art.
- Light convex edges clareia bordas voltadas para fora, como os cantos de uma caixa.
- Em animações, Steady evita que as bordas de sombra pisquem entre quadros e Drop one-frame lines remove linhas internas que aparecem em um só quadro.

### Chaves de animação para imagens com quadros próprios
- Uma imagem com vários quadros ganha um grupo Animação no inspetor: escolha o que toca a partir do quadro atual (todos, uma tag do documento do Chickxel, um quadro ou um intervalo), o que acontece no fim (loop, uma vez, vai e volta) e a velocidade.
- Alterar adiciona uma chave de animação laranja no quadro atual; a animação recomeça nessa chave e vai até a próxima.
- Ao expandir um objeto na linha do tempo, a linha Animação mostra barras laranja com o que toca; células com chave de animação ficam laranja na linha do objeto.
- A exportação para motores de jogo e a exportação de imagens seguem essas chaves.

### Camadas de objeto 3D
- Nova camada de objeto 3D (menu Quadro/Camada ou Novo na linha do tempo): escolha um arquivo de modelo 3D na janela do modelo 3D ou clique em Adicionar como camada em Pixel para 3D. O modelo e seus arquivos auxiliares ficam dentro do projeto.
- Com a camada selecionada, a barra de ferramentas muda para Mover 3D, Girar 3D e Escalar 3D. Arraste em qualquer lugar da tela para mudar só o quadro atual; as configurações da ferramenta mostram posição, rotação e escala em números.
- Cada quadro guarda sua própria transformação, sem preencher os intermediários, e o resultado é composto e exportado como pixels 2D na ordem das camadas.
- Clique com o botão direito na camada para Reabrir modelo 3D (mudar aparência, tamanho ou o modelo redesenha todos os quadros) ou Converter em camada de pixels para pintar nela.

### Pixel para 3D: faces opostas mantêm sua parte
- Quando as duas faces opostas estão desenhadas e suas partes dividem o bloco sem sobra (metade e metade por padrão), editar uma não muda mais a outra, então um buraco cavado por cima continua ao pintar a de baixo.
- A janela da parte fica aberta ao mudar o número, tem botão de fechar e fecha ao clicar de novo na mesma etiqueta.
- Enquanto está aberta, a prévia 3D rotula cada lado com seu nome e número de células.

### Janela de efeitos: prévia ao arrastar, Shift para recortar
- Enquanto você arrasta uma linha de efeito, ou uma caixa das abas de efeitos ou predefinições, para a lista, a tela, a prévia antes/depois e a faixa de quadros já mostram o resultado. Esc ou soltar fora da lista cancela.
- Segure Shift ao arrastar para soltar o efeito como filho da linha sob o ponteiro: ele fica logo depois com Recortar no efeito acima ligado.

### Outras correções e melhorias
- A aba Animação leva (beta) enquanto ainda está em teste.

## v1.14.162 (2026-12-03)

### Mais oito idiomas de interface
- Chinês simplificado, chinês tradicional, japonês, espanhol, português brasileiro, alemão, francês e russo agora vêm incluídos no aplicativo. Escolha um em Preferências > Geral > Idioma da interface e reinicie.
- Na primeira execução, o Chickxel escolhe o idioma correspondente ao do seu computador, inclusive quando ele está configurado para outra região do mesmo idioma (por exemplo, português de Portugal abre em português brasileiro).
- Esses idiomas ainda podem ser editados célula por célula com um CSV de tradução, e uma célula cujo texto em inglês mudar em uma atualização será exibida em inglês até ser traduzida novamente.

### O guia nos mesmos oito idiomas
- O guia do site e o guia do aplicativo (F1) foram traduzidos para os mesmos oito idiomas. O aplicativo abre o guia no idioma da sua interface ou, se não houver guia nesse idioma, abre o guia em inglês.
- Os nomes de menus e botões no guia correspondem aos rótulos do aplicativo nesse idioma.

### Pixel to 3D: recolher painéis laterais, caixa Canvas em janela própria
- Dois botões no topo da barra de ferramentas do Pixel to 3D recolhem ou expandem o painel esquerdo e o painel da paleta, como o botão Arquivos na tela Desenhar. O app lembra quais painéis você recolheu.
- O botão à direita do título da caixa Canvas abre essa caixa em uma pequena janela própria. Ela fica sempre acima da janela principal, se oculta enquanto você olha outra aba, e fechá-la devolve a caixa ao lugar.
