# Alterações

Esta é uma tradução do CHANGELOG.md (original em inglês) com os mesmos títulos de versão.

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
