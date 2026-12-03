# Alterações

Esta é uma tradução do CHANGELOG.md (original em inglês) com os mesmos títulos de versão.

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
