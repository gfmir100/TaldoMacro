# TinyTask Pro

Recriação do **TinyTask 1.77** com as funções do original e as melhorias pedidas:
velocidades **1,5x / 2,5x** (e outras), **pausa/continua** e uma nova forma de
**detecção de imagem**: durante a gravação, pressione **F9** sobre o alvo para
capturar um pequeno trecho da tela e gravar um clique baseado nessa imagem.

O aplicativo é um único `TinyTaskPro.exe` (portátil, sem instalador), feito para
Windows com .NET Framework 4.8 (já incluído no Windows 10/11).

---

## Atalhos padrão

| Ação | Tecla |
|---|---|
| Iniciar / parar gravação | **F12** |
| Reproduzir / pausar / continuar | **F8** |
| Capturar imagem no cursor (durante a gravação) | **F9** |
| Parada de emergência | **Pause** ou **Scroll Lock** |
| Atalhos extras herdados do original | **Ctrl+Shift+Alt+R** (gravar) e **Ctrl+Shift+Alt+P** (reproduzir) |

Todos os atalhos de gravação, reprodução e captura podem ser trocados no menu
(botão direito → **Atalhos**). Se dois atalhos entrarem em conflito, o programa
avisa e não aplica a troca.

---

## Como usar

1. Execute `TinyTaskPro.exe`. Uma barra compacta aparece (arraste pela área vazia
   para mover; a posição fica salva).
2. **F12** inicia a gravação. O status mostra `REC` e o tempo.
3. Faça as ações normalmente: movimentos, cliques, roda do mouse e teclado são
   gravados com os tempos.
4. Para um clique por imagem: posicione o cursor sobre o alvo e pressione
   **F9**. O clique por imagem é gravado ali. Se você também clicar no local
   logo em seguida, esse clique físico é incorporado (não duplica). Um clique
   sem F9 é um clique normal.
5. **F12** encerra a gravação.
6. **F8** reproduz. **F8** novamente pausa/continua. **Pause** ou **Scroll Lock**
   param imediatamente.
7. Botão direito na barra abre o menu: velocidade, repetições, detecção de
   imagem, arquivos, atalhos, imagem da barra e exportação para EXE.

Cliques na própria barra não são gravados. Durante a gravação a barra não rouba
o foco da janela alvo.

---

## Melhorias em relação ao original

- **Velocidade**: presets `0,5x`, `1x`, **`1,5x`**, `2x`, **`2,5x`**, `4x`, `8x`
  e valor personalizado de 0,1x a 100x (o original ia de 1 a 100).
- **Pausa real**: F8 pausa no meio da reprodução e continua de onde parou.
- **Captura de imagem por tecla (F9)**: nada é capturado automaticamente em
  cada clique; você decide quando marcar um clique por imagem, apertando F9
  antes do clique.
- **Ajustes de imagem**: tamanho do trecho, tolerância, tempo de espera,
  busca local primeiro e comportamento quando a imagem não é encontrada.
- **Barra de progresso** e status detalhado (`REC`, `PLAY`, `PAUSADO`, eventos,
  velocidade e repetição).
- **Instância única**, DPI aware e sem roubo de foco.
- **Exportação para EXE** com a gravação embutida (o EXE se reproduz sozinho ao
  abrir, com a velocidade e as repetições escolhidas).

---

## Detecção de imagem

- **F9** captura um trecho de `24`, `32` (padrão), `40`, `48` ou `64` px em volta
  do cursor (o cursor não aparece na imagem, o que é bom para a busca).
- O F9 **já grava o clique por imagem** no local capturado. Se você clicar no
  mesmo local logo em seguida (até ~1,2 s), esse clique físico é **incorporado**
  e não vira um segundo clique. Clique sem F9 = clique normal na posição
  gravada.
- O clique gravado usa a **posição relativa** dentro do trecho. Assim, se a
  imagem for encontrada deslocada, o clique acontece no lugar certo.
- Na reprodução:
  1. procura primeiro perto do local gravado (≈400 px, mais rápido);
  2. se não achar, procura na tela inteira;
  3. tenta de novo por até **5 s** (ajustável de 0 a 120 s);
  4. usa **correlação cruzada normalizada** em escala de cinza (tolera pequenas
     mudanças de brilho); precisão padrão de **85%** (50–99%).
- Se não encontrar:
  - **Aguardar imagem (padrão)**: continua procurando até a imagem aparecer,
    clica e segue para a próxima etapa. A barra mostra `AGUARDANDO IMAGEM` e o
    tempo de espera; `Pause`/`Scroll Lock` param imediatamente;
  - **Pular o clique**;
  - **Parar a reprodução**.
  A espera configurada vale para *Pular* e *Parar*; no modo **Aguardar** ela é
  ignorada (a espera é ilimitada).
- Dicas: capture regiões com detalhes (ícones, textos, bordas), evite áreas
  animadas, piscando ou com o cursor em cima. O casamento é na mesma escala
  (não há rotação/zoom).

---

## Arquivos e formatos

- `TinyTaskPro.ini` — configurações (posição da barra, atalhos, velocidade,
  repetições, opções de imagem, imagem da barra). Fica ao lado do EXE.
- `*.mtrec` — gravação do TinyTask Pro (formato binário próprio).
- **Exportar EXE autônomo** — copia o player e anexa a gravação; o novo EXE
  abre já reproduzindo. Não requer arquivos auxiliares.

As gravações do TinyTask original (`*.rec`) **não** são compatíveis: o formato
original é compactado de forma proprietária. Para migrar, grave novamente ou
use o exportador do próprio TinyTask Pro.

---

## Atualizações e publicação no GitHub

O app tem um verificador de atualizações integrado:

- menu **Atualizações → Verificar agora**;
- **Verificar ao iniciar** (no máximo uma vez a cada 24 h, com aviso discreto);
- **Configurar repositório...** — já vem com `gfmir100/TinyTaskPro`; troque se
  usar outro repositório;
- **Abrir página de releases**.

Ele consulta a última Release pública no GitHub, compara a versão da tag com a
versão do EXE e mostra as notas, com botões para baixar/abrir a release. O
repositório precisa ser **público** para a consulta sem token.

A publicação também está automatizada:

- `release.ps1 -Version 1.2.3` atualiza a versão, compila, cria a tag `v1.2.3`
  e envia para o GitHub;
- o workflow `.github/workflows/release.yml` compila no GitHub Actions e cria a
  Release com `TinyTaskPro.exe` + ZIP.

Passo a passo completo em **[README-GITHUB.md](README-GITHUB.md)**.

---

## O que a análise do original mostrou

O alvo foi `tinytask-1-77.exe` (PE32 GUI, ~36 KB, 4 seções, sem assinatura
digital) e o `tinytask-1-77.ini`. A análise estática de imports e strings
mostrou:

- gravação/reprodução de mouse e teclado com tempos, velocidade de 1–100,
  repetições e reprodução contínua;
- atalhos globais, incluindo os padrões `Ctrl+Shift+Alt+R` / `Ctrl+Shift+Alt+P`,
  e parada por `Pause`/`ScrollLock`;
- arquivos `.rec`, diálogos de abrir/salvar, `ShellExecute` para o site,
  `GetPrivateProfile*` para o INI e `comdlg32` para os diálogos;
- toolbar desenhada com GDI (`BitBlt`, `GetPixel`, `CreateBitmap`) e suporte a
  imagem BMP personalizada;
- "compilação" para um `.exe` autônomo com velocidade e repetições;
- imports `GetAsyncKeyState`/`GetCursorPos`/`SetTimer`/`keybd_event` e ausência
  de `SetWindowsHookEx`, indicando captura por temporizador (polling).

O TinyTask Pro usa **hooks globais de baixo nível** (`WH_KEYBOARD_LL`/
`WH_MOUSE_LL`) para gravar e **`SendInput`** para reproduzir — mais preciso que
o polling do original — e mantém o mesmo conceito de barra compacta, atalhos,
velocidade, repetições, arquivos e parada de emergência.

---

## Estrutura do projeto

```
TinyTaskPro/
  TinyTaskPro.exe        aplicativo final
  TinyTaskPro.ini        configurações (criado ao abrir)
  build.ps1              compila com o csc do .NET Framework 4.8
  make_icon.ps1          gera src/app.ico
  release.ps1            publica uma versão (commit + tag + push)
  README.md              este manual
  README-GITHUB.md       passo a passo de GitHub, Actions e atualizações
  .github/workflows/     workflow que compila e cria a Release
  src/
    Native.cs            hooks globais e SendInput
    Model.cs             gravação, payload do EXE e INI
    ImageMatch.cs        busca de imagem (NCC + amostragem)
    Dialogs.cs           diálogos numéricos e de imagem
    UpdateChecker.cs     consulta a última Release no GitHub
    UpdateDialog.cs      diálogo de atualização e prompt de repositório
    MainForm.cs          barra, gravação, reprodução e menus
    Program.cs           entrada e autoteste
    AssemblyInfo.cs      versão/descrição do EXE
    app.manifest         DPI aware
    app.ico              ícone
```

Para recompilar:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Opcional (autoteste do buscador de imagem, sem interface):

```powershell
.\TinyTaskPro.exe --selftest
# grava o resultado em selftest.txt
```

---

## Diagnóstico

Se a captura ou a reprodução não se comportar como esperado, você pode gerar um
log com as posições, scores da busca de imagem e decisões de fallback:

```powershell
$env:MT_DEBUG_LOG="1"
.\TinyTaskPro.exe
```

O arquivo `TinyTaskPro_debug.log` (ao lado do EXE) registra cada F9, cada clique,
as buscas de imagem (posição e score) e o que foi feito quando a imagem não foi
encontrada. Feche o app e apague o log quando terminar.

---

## Limitações e cuidados

- A imagem precisa estar **visível na tela** (janela não minimizada nem
  coberta). Se a janela mudar de escala/rotação, a busca pode falhar.
- Para controlar aplicativos executados **como administrador**, o TinyTask Pro
  também precisa ser executado como administrador.
- Jogos com anti-cheat podem bloquear entrada simulada; use por sua conta e
  risco e respeite os termos do jogo.
- A reprodução envia os mesmos códigos físicos de tecla; mantenha o mesmo layout
  de teclado usado na gravação.
- Gravações podem conter teclas digitadas (senhas inclusive) e trechos da tela.
  Salve e compartilhe com cuidado.
- O clique por imagem do F9 usa o botão esquerdo.
- Iniciar uma nova gravação substitui a gravação em memória; salve antes se
  precisar dela.

---

Feito a partir da engenharia reversa do TinyTask 1.77 (© 2019, tinytask.net),
com código e melhorias próprios.
