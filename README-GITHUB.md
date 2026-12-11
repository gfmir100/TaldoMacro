# Publicando versões no GitHub + atualização dentro do app

Este projeto já vem preparado para:

1. **Publicar uma versão automaticamente**: você roda um script, ele cria a tag
   `v1.2.3`; o GitHub Actions compila e cria a Release com o EXE e um ZIP.
2. **Verificar atualizações dentro do app**: menu **Atualizações → Verificar
   agora** (e verificação silenciosa ao iniciar, a cada 24 h).

> O verificador dentro do app consulta a API pública do GitHub sem token.
> Por isso, **o repositório precisa ser público**. Se ele for privado, a API
> retorna 404; nesse caso use um repositório público só para releases ou um
> JSON público no GitHub Pages.

---

## 1. Crie o repositório no GitHub

No site do GitHub: **New repository**.

- Nome sugerido: `TaldoMacro`
- Visibilidade: **Public** (recomendado para a verificação de atualizações)
- Não precisa marcar "Add a README" (o projeto já tem).

Anote o endereço, por exemplo:

```
https://github.com/SEU_USUARIO/TaldoMacro
```

---

## 2. Instale o Git (esta máquina ainda não tem)

Baixe e instale o **Git for Windows**:

- https://git-scm.com/download/win

Ou use o **GitHub Desktop** (https://desktop.github.com/), que já inclui o Git.

Depois de instalar, feche e abra o terminal e confira:

```powershell
git --version
```

Configure seu nome/e-mail (uma vez só):

```powershell
git config --global user.name "Seu Nome"
git config --global user.email "seu@email.com"
```

Opcional: instale o GitHub CLI para criar o repositório pelo terminal:

```powershell
winget install --id GitHub.cli
gh auth login
```

---

## 3. Primeiro envio do projeto

Na pasta `TaldoMacro`:

```powershell
git init
git add .
git commit -m "TaldoMacro 2.0.0"
git branch -M main
git remote add origin https://github.com/SEU_USUARIO/TaldoMacro.git
git push -u origin main
```

Na primeira vez, o Git Credential Manager abre o navegador para você entrar no
GitHub. Depois disso os próximos `push` são automáticos.

> O `.gitignore` já deixa de fora o EXE compilado, o INI, logs e artefatos de
> teste. O código-fonte, o ícone, o workflow e os scripts vão para o repositório.

---

## 4. Publique a primeira versão

Feche o TaldoMacro antes de publicar (o EXE não pode estar em uso).

```powershell
.\release.cmd -Version 2.0.0
```

O script:

1. grava a versão em `src/AssemblyInfo.cs`;
2. compila localmente (para pegar erro antes de enviar);
3. faz commit e cria a tag `v2.0.0`;
4. envia a branch e a tag para o GitHub.

A tag dispara o workflow `.github/workflows/release.yml`, que:

- injeta a versão da tag no `AssemblyInfo.cs`;
- compila com o `build.ps1`;
- gera `TaldoMacro-v2.0.0.zip`;
- cria a Release com `TaldoMacro.exe` e o ZIP.

Acompanhe em **Actions** e depois em **Releases** no GitHub.

---

## 5. Configure o repositório dentro do app

O app já vem apontando para `gfmir100/TaldoMacro`. Se você renomear o
repositório ou fizer um fork, troque em:

1. clique com o botão direito na barra;
2. **Atualizações → Configurar repositório...**;
3. informe `SEU_USUARIO/TaldoMacro` (só isso, sem `https://github.com/`);
4. opcional: deixe **Verificar ao iniciar** marcado;
5. use **Atualizações → Verificar agora**.

Na primeira vez ele deve dizer que você está na versão mais recente.

---

## 6. Teste uma atualização de verdade

1. Faça uma mudança qualquer no app.
2. Publique:

```powershell
.\release.cmd -Version 2.0.2
```

3. Espere o Actions terminar e a Release `v2.0.2` aparecer.
4. No app instalado (versão 2.0.1), use **Atualizações → Verificar agora**.
5. Deve aparecer o diálogo com a versão nova, as notas e os botões
   **Baixar atualização** / **Página da release**.

O download abre no navegador; feche o app, substitua o `TaldoMacro.exe` e abra
de novo. (Não fazemos substituição automática do EXE em execução para evitar
bloqueios e risco de corromper o arquivo.)

---

## 7. Licenças (30 dias)

O app exige uma licença assinada. A chave pública já está no código; a privada
fica **fora do repositório** em:

```
C:\Users\Administrator\Documents\TaldoMacro-keys\license-private.xml
```

Faça backup e **nunca** commite esse arquivo.

### Configurar a emissão pelo GitHub

1. No GitHub: **Settings → Secrets and variables → Actions → New repository
   secret**.
2. Nome: `LICENSE_PRIVATE_KEY`.
3. Valor: o conteúdo XML de `license-private.xml`.
4. Em **Actions → Issue license → Run workflow**, informe nome, dias (30),
   ID opcional e dev (`false` para clientes).
5. Baixe o artifact `taldomacro-license` e envie o `license.key` ao cliente.

Sem o secret, o workflow de emissão falha; o script local continua funcionando.

### Emitir localmente (mais privado)

Guia completo: **[GUIA-LICENCAS.md](GUIA-LICENCAS.md)**.

```powershell
.\manage-licenses.cmd new -Name "Cliente" -Days 30
```

O gerenciador cria o `.key`, registra no controle local
(`Documents\TaldoMacro-licenses\issued.json`), e permite listar, validar e
revogar:

```powershell
.\manage-licenses.cmd list
.\manage-licenses.cmd revoke -Id "<id>"
```

Alternativa direta:

```powershell
powershell -ExecutionPolicy Bypass -File tools\sign-license.ps1 `
  -Name "Cliente" -Days 30 -OutFile "cliente.key"
```

### Revogar

- **Actions → Revoke license → Run workflow** com o ID da licença; ou
- edite `licenses/revoked.json` e faça commit.

O app busca a lista pela **API de conteúdo do GitHub** (fresca) e usa cache
quando offline. A revogação vale na próxima abertura. Para desfazer:
`manage-licenses.cmd unrevoke -Id <id>` e publique.

### Anti-engenharia-reversa

O app bloqueia localmente ao detectar depurador/ferramentas de análise e grava
`%APPDATA%\TaldoMacro\tamper.flag`, mostrando o ID da licença. Revogue esse ID no
workflow. É uma dissuasão: proteção client-side pode ser contornada. A licença
**dev** do proprietário ignora o anti-RE e não deve ser distribuída. Para
desbloquear um falso positivo, apague o `tamper.flag`.

> Em repositório público, o artifact da licença pode ser acessível a quem tem
> leitura. Para privacidade total, emita localmente ou use um repositório
> privado para o workflow.

---

## Como a verificação funciona

- O app chama:
  `https://api.github.com/repos/SEU_USUARIO/TaldoMacro/releases/latest`
- Lê `tag_name`, `body`, `html_url` e os assets.
- Compara a versão da tag com a versão do próprio EXE (`AssemblyVersion`).
- Se for mais nova, mostra o diálogo (manual) ou um aviso discreto (automático).
- A verificação automática roda no máximo **1 vez a cada 24 h**; o menu
  **Verificar agora** ignora esse intervalo.
- Prefere o asset `TaldoMacro.exe`; se não existir, usa um `.zip`; senão abre a
  página da release.
- Requer internet e repositório público. Limite da API sem token: 60 consultas
  por hora por IP (mais que suficiente).

---

## Reutilizar em outros aplicativos

Para cada app WinForms:

1. Copie `src/UpdateChecker.cs` e `src/UpdateDialog.cs` (ajuste o namespace e o
   nome do produto nas mensagens).
2. Copie `.github/workflows/release.yml` e ajuste:
   - o caminho do projeto/build;
   - o nome do EXE (`TaldoMacro.exe` → `SeuApp.exe`);
   - o nome do ZIP.
3. Copie `release.ps1` e ajuste o caminho do `AssemblyInfo.cs` e o nome da tag,
   se quiser.
4. No app, adicione o menu de atualizações e as configurações
   `update_repo` / `update_check` / `update_last`, como neste projeto.
5. Garanta que o `AssemblyVersion` seja a fonte da versão exibida/comparada.
6. Nomeie o asset do EXE com o nome do app (o seletor prefere nomes que
   contenham o nome do produto).

O restante (tag, build, release, comparação de versão) é igual.

---

## Problemas comuns

| Sintoma | Causa provável |
|---|---|
| "Nenhuma release encontrada" | Repositório privado, nome errado ou ainda sem release |
| "Limite de consultas do GitHub atingido" | Muitas consultas sem token; espere ou use um token via proxy (não recomendado embutir) |
| Actions não rodou | A tag não foi enviada, ou o workflow não está no commit da tag |
| Versão não muda no app | `AssemblyVersion` não foi atualizado; use o `release.ps1` e confira a Release |
| Erro no build do Actions | Algum arquivo não foi commitado (ex.: `src/app.ico`) |
| Download não abre | O asset não existe na release; o botão "Página da release" continua funcionando |

---

## Segurança

- Não coloque token do GitHub dentro do app.
- Use repositório público para a checagem sem autenticação.
- Baixe sempre pela página oficial de Releases do seu repositório.
- O app não executa nada automaticamente; ele apenas verifica e abre o download.
