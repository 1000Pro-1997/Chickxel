# Como contribuir com o Chickxel

[English](CONTRIBUTING.md) · [한국어](CONTRIBUTING.ko.md) · [日本語](CONTRIBUTING.ja.md) · [简体中文](CONTRIBUTING.zh-Hans.md) · [繁體中文](CONTRIBUTING.zh-Hant.md) · [Español](CONTRIBUTING.es.md) · [Português (Brasil)](CONTRIBUTING.pt-BR.md) · [Deutsch](CONTRIBUTING.de.md) · [Français](CONTRIBUTING.fr.md) · [Русский](CONTRIBUTING.ru.md) · [Türkçe](CONTRIBUTING.tr.md) · [Bahasa Indonesia](CONTRIBUTING.id.md) · [Tiếng Việt](CONTRIBUTING.vi.md) · [ไทย](CONTRIBUTING.th.md)

Este documento é uma tradução do CONTRIBUTING.md (original em inglês).

Correções de bugs, traduções, correções de documentação e novos recursos são bem-vindos como pull requests.

## Antes de começar

| O que você tem | Para onde enviar |
|---|---|
| Um bug, um incômodo ou uma ideia | [Discord](https://discord.gg/Avw7aUVxqr) ou [Issues](https://github.com/1000Pro-1997/Chickxel/issues) (informe a versão em **Ajuda > Sobre o Chickxel…** e seu sistema operacional) |
| Uma mudança pequena: erro de digitação, tradução, correção clara de bug | Um pull request, diretamente |
| Um novo recurso ou uma mudança na interface | Primeiro uma issue ou mensagem no Discord, para combinarmos a abordagem antes de você investir tempo |
| Um recurso visual (efeito, paleta, pincel etc.) | Não é pull request: envie pelo app com **Publicar online** |

## Como um pull request é tratado

1. Faça um fork do repositório, crie um branch e abra um pull request para `main`.
2. A CI compila o app e roda os testes no Windows, macOS e Linux. Para quem contribui pela primeira vez, a CI começa depois que o mantenedor aprova a execução.
3. O mantenedor revisa todas as mudanças. Só o mantenedor pode fazer o merge, e pode pedir ajustes antes.
4. Os pull requests são unidos com squash merge em um único commit.
5. O mantenedor escreve o registro de alterações e as notas de versão. Não edite os arquivos `CHANGELOG*.md`.

## Compilar e testar

- É preciso o SDK do .NET 10.
- Antes de enviar, os dois comandos precisam passar:

  ```
  dotnet build Chickxel.sln
  dotnet test Chickxel.sln
  ```

- O site é gerado a partir de `docs/i18n/`. Se você mudar um arquivo ali, rode `python tools/build-docs.py` e faça commit dos arquivos gerados junto. Não edite à mão o HTML gerado em `docs/`; a CI falha quando ele difere da origem.
- Mais sobre a estrutura do projeto: [DEVELOPMENT.md](DEVELOPMENT.md) (em coreano).

## Regras para mudanças

- **Nada de emojis ou caracteres de símbolo como ícones.** Botões, menus, abas e listas usam ícones vetoriais. Adicione um ícone de linha 24×24 (estilo Lucide) em `src/Chickxel.App/VectorIcons.cs` e mostre-o com `Ui.Icon`, `Ui.IconButton` ou `MenuItem.Icon`. Um novo ícone Lucide também vai para `THIRD-PARTY-NOTICES.md`.
- **Nada de emojis em documentos ou mensagens de commit** também.
- **Agrupe as configurações em caixas de grupo.** Quando uma janela ou painel mostra várias configurações, coloque as relacionadas em `Ui.Group(título, conteúdo)` em vez de uma única coluna longa.
- **A entrada de largura × altura usa `SizeField`** (`src/Chickxel.App/SizeField.cs`), não duas caixas numéricas separadas.
- **Enter não confirma uma janela nova.** Em diálogos e janelas de configuração, as ações só acontecem ao clicar em um botão, e Esc cancela.
- **Nada de texto de interface fixo no código.** Coloque textos novos em `src/Chickxel.App/Localization/UiStrings.resx` (coreano) e `UiStrings.en.resx` (inglês). Os outros idiomas são opcionais; uma tradução vazia aparece em inglês.
- **Caminhos multiplataforma.** Monte caminhos com `Path.Combine` e não crie nomes de arquivo que diferem só em maiúsculas e minúsculas.
- **Não mude finais de linha** à mão; o `.gitattributes` cuida disso.
- **Conteúdo do guia de uso** (`docs/i18n/guide*`, `src/Chickxel.App/Assets/Help/`): não o reescreva no seu pull request. Descreva no pull request o que o guia deve dizer, e o mantenedor fará a atualização. Correções de tradução são bem-vindas.

O conjunto completo de regras, escrito para pessoas e agentes de IA, está em [AGENTS.md](AGENTS.md) (em coreano).

## Traduções

- O texto do app para idiomas além de coreano e inglês fica em `src/Chickxel.App/Localization/Languages/<código>.csv`. Cada linha é `chave, tradução, original em inglês`. Mude apenas a coluna de tradução.
- Mantenha marcadores como `{0}` e `{name}`; você pode mover `{0}` e `{1}` conforme a ordem das palavras. Os testes verificam se cada tradução mantém os mesmos marcadores.
- O texto do site e do guia fica em `docs/i18n/**/*.csv`, com uma coluna por idioma. Rode `python tools/build-docs.py` depois de alterá-lo.
- Quer adicionar um novo idioma? Pergunte antes em uma issue ou no Discord.

## Licença

O Chickxel tem código disponível, mas não é código aberto. Veja [LICENSE](LICENSE).

Ao enviar um pull request, patch ou tradução, você concorda com a seção 5 da licença: confirma que tem o direito de contribuir com ele e concede ao detentor dos direitos autorais uma licença perpétua, mundial, não exclusiva, isenta de royalties e irrevogável para usá-lo, modificá-lo, distribuí-lo, sublicenciá-lo e relicenciá-lo como parte do Chickxel ou de outra forma. Recursos enviados com **Publicar online** não estão incluídos; cada pacote de recursos mantém a própria licença.

Se esta tradução diferir do original em inglês, vale o original em inglês.
