# M0.3 — Armazenamento seguro de credenciais (Secret Service)

**Projeto:** NinjaSync  
**Milestone:** M0.3 — Armazenamento seguro de credenciais  
**Branch:** `feature/m0-3-credential-store` (targets `develop`)  
**Status:** Proposto — aguardando aprovação do Product Owner  
**Versão:** 1.1 (fechamento definitivo antes da implementação)

## 1. Contexto e objetivo

A milestone M0.3 estabelece a infraestrutura de armazenamento seguro de credenciais locais usando o freedesktop Secret Service via comunicação D-Bus direta em C#.

Este módulo é necessário para a milestone M0.4 (autenticação GitHub Device Flow), que precisará armazenar access tokens e refresh tokens obtidos via OAuth.

O M0.3 **não** implementa autenticação GitHub, Gist, OAuth, Device Flow, nem tokens específicos de integração. Apenas estabelece o mecanismo de armazenamento local seguro.

## 2. Tecnologia (confirmada, não reabrir)

- **`Tmds.DBus.Protocol`** — camada de protocolo D-Bus (conexão, envio/recebimento de mensagens).
- **`Tmds.DBus.Generator`** — source generator Roslyn que cria proxies C# a partir do XML oficial `org.freedesktop.Secrets.xml`.
- **Não utilizar** `Ace4896.DBus.Services.Secrets`.
- **Não declarar** dependência de `libsecret-1.so.0` (puro D-Bus via `Tmds.DBus.Protocol`).
- **Não adicionar dependências ao projeto nesta etapa.** Apenas documentar a recomendação e a avaliação técnica.

### Interfaces D-Bus do Secret Service (verificadas)

| Interface | Caminho D-Bus | Métodos relevantes |
|-----------|---------------|-------------------|
| `org.freedesktop.Secret.Service` | `/org/freedesktop/secrets` | `OpenSession`, `CreateCollection`, `SearchItems`, `Unlock`, `GetSecrets`, `Lock` |
| `org.freedesktop.Secret.Collection` | `/org/freedesktop/secrets/collection/*` | `CreateItem`, `Delete`, `SearchItems` |
| `org.freedesktop.Secret.Item` | `/org/freedesktop/secrets/item/*` | `GetSecret`, `SetSecret`, `Delete`, `Properties` (Label, Attributes, Locked) |
| `org.freedesktop.Secret.Session` | `/org/freedesktop/secrets/session/*` | `Close` |
| `org.freedesktop.Secret.Prompt` | `/org/freedesktop/secrets/prompt/*` | `Prompt(window-id)`, `Dismiss`, sinal `Completed` |

O arquivo XML oficial está disponível em `GNOME/libsecret/org.freedesktop.Secrets.xml`.

## 3. Contratos (Core)

O contrato permanece em `NinjaSync.Core`, sem dependências externas.

### `ICredentialStore`
```csharp
namespace NinjaSync.Core.Contracts;

public interface ICredentialStore
{
    Task<ReadCredentialResult> GetAsync(string service, string account, CancellationToken cancellationToken = default);
    Task<WriteCredentialResult> SetAsync(string service, string account, string secret, CancellationToken cancellationToken = default);
    Task<DeleteCredentialResult> DeleteAsync(string service, string account, CancellationToken cancellationToken = default);
    Task<SecretServiceAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default);
}
```

### Modelos de resultados (discriminados)

**`ReadCredentialResult`** — contém `Secret` apenas em `Success`:
- `Success { string Secret }`
- `NotFound { string Message }`
- `ServiceUnavailable { string Message }`
- `ServiceLocked { string Message }`
- `AccessDenied { string Message }`
- `Duplicate { string Message }`
- `CancelledByUser { string Message }`
- `UnexpectedFailure { string Message }` (sem dados sensíveis)

**`WriteCredentialResult`** — NUNCA devolve `Secret`:
- `Success { }`
- `ServiceUnavailable { string Message }`
- `ServiceLocked { string Message }`
- `AccessDenied { string Message }`
- `Duplicate { string Message }`
- `CancelledByUser { string Message }`
- `UnexpectedFailure { string Message }`

**`DeleteCredentialResult`** — NUNCA devolve `Secret`:
- `Success { }`
- `NotFound { string Message }`
- `ServiceUnavailable { string Message }`
- `ServiceLocked { string Message }`
- `AccessDenied { string Message }`
- `Duplicate { string Message }`
- `CancelledByUser { string Message }`
- `UnexpectedFailure { string Message }`

**`SecretServiceAvailability`** — estados discriminados:
- `Available` — serviço acessível e coleção padrão desbloqueada.
- `Unavailable` — serviço não rodando / sem sessão D-Bus.
- `Locked` — coleção padrão bloqueada (não é possível afirmar se um item específico está bloqueado sem consultá-lo).
- `Unknown` — falha na verificação sem causa identificável.

`CheckAvailabilityAsync` **não** consegue determinar se um item específico está bloqueado, pois não recebe identificador de item. O estado de bloqueio de um item deve ser avaliado durante `GetAsync`, `SetAsync` ou `DeleteAsync`.

### Cancelamento da aplicação vs usuário

- **`OperationCanceledException`** é lançado quando o `CancellationToken` é cancelado pela aplicação antes ou durante uma operação.
- **`CancelledByUser`** é um resultado de operação quando o usuário final dispensa o diálogo de prompt do Secret Service.
- Os dois estados são distintos e nunca devem ser confundidos.

## 4. Fluxo completo de Prompt

Quando uma operação D-Bus retorna um `ObjectPath` de Prompt (diferente de `'/'`):

1. **Criar o proxy `Prompt`** a partir do `ObjectPath` retornado.
2. **Registrar o observador do sinal `Completed`** antes de iniciar a interação.
3. **Invocar `Prompt(window-id)`**.
4. **Aguardar `Completed`**.
5. **Interpretar `dismissed` e `result`**:
   - `dismissed == true` → verificar a **origem** do encerramento:
     - Se o **usuário** dispensou o prompt → `CancelledByUser`.
     - Se a **aplicação** dispensou o prompt em resposta ao `CancellationToken` → `OperationCanceledException`.
   - `dismissed == false` → interpretar o `result` específico da operação.
6. **Validar o resultado específico**:
   - Para `Unlock`: verificar se o `ObjectPath` solicitado consta na lista de objetos efetivamente desbloqueados (`unlocked`).
   - Para `CreateItem`: recuperar o `ObjectPath` do item retornado pelo resultado quando aplicável.
   - Para `Delete`: validar o resultado específico da exclusão.
7. **Prosseguir somente quando o desbloqueio ou a operação estiver efetivamente concluído.**

**Não presumir sucesso apenas porque o prompt foi concluído.**

**Regras adicionais:**
- Não classificar o simples retorno de um Prompt como `ServiceLocked`.
- Tratar a corrida entre `Completed` e `Dismiss`: se `Completed` já foi emitido quando `Dismiss` for chamado, não falhar silenciosamente.
- Tratar encerramento da conexão e invalidação do objeto Prompt durante a espera.
- **O prompt não deve ser iniciado em fire-and-forget.** A operação que gerou o Prompt deve aguardar sua resolução antes de prosseguir.
- Na corrida entre `Completed` e `Dismiss`, preservar a origem do cancelamento. Nunca inferir que o usuário cancelou apenas porque `dismissed == true`.
- Se `Completed` ocorrer antes de a aplicação conseguir dispensar o prompt, processar o resultado real da operação.

---

## 5. Desbloqueio de itens

Não assumir que desbloquear a coleção desbloqueia todos os itens automaticamente.

A implementação deve:
- **Consultar a propriedade `Locked`** do item quando necessário.
- **Desbloquear o item específico** via `Unlock` quando estiver bloqueado.
- **Interpretar corretamente os resultados de `Unlock`**: `(Array<ObjectPath> unlocked, ObjectPath prompt)`. Se `unlocked` contém o caminho do item, está desbloqueado. Se `prompt` for válido (diferente de `'/'`), iniciar o fluxo de Prompt.
- **Tratar o estado de bloqueio que pode mudar entre a consulta e a operação** (corrida): se o item ficou bloqueado entre a consulta e a operação, a operação falhará com erro de acesso; tratar como `ServiceLocked` ou repetir o desbloqueio do item.
- **A disponibilidade geral do serviço não deve abrir prompts automaticamente.** Prompts só surgem como resultado explícito de operações que exigem desbloqueio.

### Mapeamento de erros de bloqueio (corrigido)

| Erro D-Bus | Resultado público |
|------------|-------------------|
| `IsLocked` | `ServiceLocked` |
| `AccessDenied` | `AccessDenied` |
| Serviço indisponível / sem sessão D-Bus | `ServiceUnavailable` |
| Falha desconhecida ou não mapeável | `UnexpectedFailure` |

**Não classificar todo erro de acesso como bloqueio.** Se houver uma corrida entre consultar a propriedade `Locked` e executar a operação, mapear o erro efetivamente recebido. **Não converter indiscriminadamente falhas desconhecidas em `ServiceLocked`.**

---

## 6. Semântica de `SetAsync` — upsert (corrigida)

`SetAsync` é um **upsert**:

| Cenário | Ação |
|---------|------|
| Nenhum item encontrado com os atributos de busca | `CreateItem` com `replace=false` |
| Um item encontrado | Desbloquear, se necessário, e atualizar via `SetSecret` |
| Mais de um item encontrado | Retornar `Duplicate` (inconsistência explícita) |

**Não utilizar** `CreateItem(replace=true)` indiscriminadamente.

### Concorrência de `CreateItem` (corrigida)

A especificação Secret Service **não garante** que `CreateItem(replace=false)` rejeite a criação de um item com atributos já existentes. Portanto:

- **Busca seguida de criação não é operação atômica.**
- `replace=false` **não garante unicidade.**
- Duas instâncias podem criar itens duplicados simultaneamente.
- Ambas as criações podem retornar sucesso.
- A duplicidade será detectada em operações posteriores (busca subsequente encontra múltiplos itens).
- **Não prometer detecção imediata.**
- **Não prometer prevenção de concorrência entre processos.**
- **Não introduzir lock global ou mecanismo externo nesta milestone.**

**Teste de item existente:**
1. Gravar um segredo inicial.
2. Executar `SetAsync` com um novo segredo.
3. Confirmar sucesso.
4. Executar `GetAsync`.
5. Confirmar que o novo segredo foi recuperado.

`Duplicate` é reservado à existência de múltiplos itens ou à corrida entre processos durante a criação.

---

## 7. Sessão criptográfica (detalhada)

### 7.1 Fluxo obrigatório para `CreateItem`

1. Garantir que a sessão D-Bus esteja aberta (`OpenSession` já executado).
2. Negociar o algoritmo de sessão DH (`dh-ietf1024-sha256-aes128-cbc-pkcs7`).
3. Derivar a chave de sessão via HKDF-SHA256.
4. Gerar IV aleatório de 16 bytes com fonte criptograficamente segura.
5. Criptografar o segredo com AES-128-CBC e PKCS#7.
6. Construir a estrutura `Secret` D-Bus (`(oayays)`) com sessão, parâmetros de criptografia, IV e ciphertext.
7. Invocar `CreateItem` com a estrutura já preparada.
8. Processar eventual Prompt (ver seção 4).
9. Validar o resultado e recuperar o objeto do item criado.
10. Liberar recursos e buffers temporários.

### 7.2 Fluxo obrigatório para `SetSecret`

1. Verificar a existência e unicidade do item via `SearchItems`.
2. Desbloquear o item, se necessário (ver seção 5).
3. Garantir uma sessão válida (`OpenSession` já executado).
4. Preparar a estrutura `Secret` criptografada (mesmo procedimento de CreateItem).
5. Invocar `SetSecret` com a estrutura já preparada.
6. Processar eventual erro ou interação necessária.
7. Liberar recursos e buffers temporários.

### 7.3 Fluxo obrigatório para `GetSecret`

1. Verificar a existência e unicidade do item via `SearchItems`.
2. Desbloquear o item, se necessário (ver seção 5).
3. Garantir uma sessão válida (`OpenSession` já executado).
4. Invocar `GetSecret` com o objeto `Session`.
5. Receber a estrutura `Secret` D-Bus.
6. Validar sessão e parâmetros recebidos (algoritmo, IV, parâmetros de criptografia).
7. Descriptografar o conteúdo (AES-128-CBC, PKCS#7).
8. Retornar o segredo somente em `ReadCredentialResult.Success`.
9. Liberar recursos e buffers temporários.

Não simplifique essas etapas em um fluxo genérico que esconda diferenças entre operações. A especificação deve identificar claramente quando a criptografia e a descriptografia acontecem.

### 7.4 Parâmetros DH (especificados)

- **Grupo:** IETF Second Oakley Group, 1024 bits.
- **Derivação de chave:** HKDF-SHA256.
- **Salt:** nulo.
- **Info:** vazio.
- **Chave derivada:** AES-128.
- **Cifra:** AES-CBC.
- **Preenchimento:** PKCS#7.
- **IV:** 16 bytes.
- **Chaves públicas:** inteiros sem sinal em big-endian.
- **Estrutura D-Bus Secret:** `(oayays)`.

### 7.5 Componente responsável pela negociação DH

**Decisão técnica:** A aplicação (não o `Tmds.DBus.Protocol`) implementa a negociação Diffie-Hellman. O `Tmds.DBus.Protocol` apenas transporta as mensagens D-Bus; ele não implementa negociação criptográfica.

**Recomendação de biblioteca:** `BouncyCastle.Cryptography` (via pacote NuGet `BouncyCastle.Cryptography`).

**Justificativa:**
- Suporta Diffie-Hellman com parâmetros customizados (grupo Oakley 1024 bits, gerador 2).
- Suporta representação de inteiros unsigned big-endian via `Org.BouncyCastle.Math.BigInteger`.
- Suporta HKDF-SHA256 via `Org.BouncyCastle.Crypto.Agreement.Kdf`.
- Suporta AES-128-CBC com PKCS#7.
- Maturidade comprovada, amplamente usada, licença MIT.
- Compatível com .NET 10 e Linux.
- Não depende de código nativo (puro C#).

**Alternativa considerada e rejeitada:** APIs nativas do .NET (`System.Security.Cryptography`). O `ECDiffieHellman` implementa apenas Diffie-Hellman sobre curvas elípticas (ECDH), não DH clássico com parâmetros customizados do grupo Oakley 1024 bits. Não há classe pública no .NET nativo que permita criar parâmetros DH clássicos com primo e gerador específicos do RFC 2409/RFC 3526 de forma simples e multiplataforma.

**Limitação conhecida:** Adicionar `BouncyCastle.Cryptography` introduz uma dependência externa. Esta decisão deve ser reavaliada se o Product Owner preferir evitar dependências de criptografia de terceiros.

**Não adicionar a dependência ao projeto nesta etapa.** Apenas documentar a recomendação.

### 7.6 Limitação de segurança

A criptografia de transporte DH definida pelo Secret Service **não oferece proteção contra ataques man-in-the-middle.** Não apresentá-la como autenticação criptográfica completa do canal. Não afirmar que o algoritmo fornece proteção superior à especificada.

## 8. Segurança de dados

- `ReadCredentialResult` contém `Secret` apenas em `Success`.
- `WriteCredentialResult` nunca devolve `Secret`.
- `DeleteCredentialResult` nunca devolve `Secret`.
- `CancelledByUser` é distinguível de `ServiceLocked` e de `OperationCanceledException`.
- `UnexpectedFailure` não expõe segredos nem dados sensíveis em mensagens de erro ou logs.
- O contrato recebe `string`, que é imutável no .NET. **Não afirmar** que é possível zerar completamente o segredo recebido ou todas as cópias gerenciadas.
- Documentar: limpeza de buffers temporários mutáveis quando possível; nenhum segredo em logs, exceções ou mensagens; a eliminação completa do segredo da memória gerenciada **não é garantida**.

## 9. Cancelamento

| Momento | Comportamento |
|---------|---------------|
| **Antes da operação** | Respeitar o `CancellationToken` (verificar `IsCancellationRequested` antes de iniciar chamadas D-Bus). |
| **Conexão** | Propagar o token quando suportado (ex.: `ConnectAsync` do `Tmds.DBus.Protocol` aceita `CancellationToken`). |
| **Chamada D-Bus já iniciada** | Não prometer cancelamento remoto sem suporte real (o proxy gerado não expõe token por chamada individual). |
| **Prompt pendente** | Se o token for cancelado enquanto um prompt está aguardando resposta do usuário: enviar `Dismiss` ao prompt (quando apropriado) e tratar a corrida com `Completed`. Se `Completed` já foi emitido, considerar a operação concluída; se `Dismiss` for processado primeiro, retornar `CancelledByUser`. |

**Cancelamento da aplicação (`OperationCanceledException`) ≠ `CancelledByUser` (usuário dispensou o prompt).** Não misturar.

**Como a implementação futura deverá manter o controle da origem do encerramento:**
- Registrar explicitamente quando a aplicação inicia um `Dismiss`.
- Comparar a origem do encerramento (`ApplicationDismiss` vs `UserDismiss` vs `CompletedFirst`).
- Sincronizar a conclusão do sinal `Completed` e a solicitação de cancelamento para evitar resultados contraditórios.
- Garantir que o resultado final seja determinado uma única vez.
- Tratar `Dismiss` enviado após `Completed` já ter sido recebido (não reinterpretar como cancelamento do usuário).

Não usar `Task.WaitAsync(ct)` nem `CancellationTokenSource` externo como evidência de cancelamento efetivo da operação D-Bus subjacente.

---

## 9. Testes determinísticos

### 9.1 Testes unitários (sem D-Bus, com mock/abstração de Infrastructure)
- `GetAsync` → `NotFound` quando não há credencial.
- `SetAsync` + `GetAsync` → recupera o mesmo segredo (upsert).
- `SetAsync` com item já existente → atualiza via `SetSecret`, depois `GetAsync` retorna o novo segredo.
- `SetAsync` com múltiplos itens encontrados → `Duplicate`.
- `DeleteAsync` → remove; `GetAsync` posterior → `NotFound`.
- `DeleteAsync` de item inexistente → `NotFound`.
- `CheckAvailabilityAsync` → `Unavailable` quando serviço não responde (mock).
- `CancellationToken` disparado antes da chamada → `OperationCanceledException` propagado.
- Resultado de prompt com `dismissed=true` e cancelamento do usuário → `CancelledByUser`.
- Resultado de prompt com `dismissed=true` e cancelamento da aplicação → `OperationCanceledException`.
- Resultado de prompt com `dismissed=false` → prosseguir normalmente.

### 9.2 Testes específicos de Prompt e Unlock
- Unlock imediato com o item presente no retorno `unlocked`.
- Unlock com Prompt e item presente no resultado de `Completed`.
- Prompt dispensado pelo usuário → `CancelledByUser`.
- Prompt concluído sem desbloquear o item solicitado → falha explícita.
- `CreateItem` cujo resultado depende do Prompt.
- Corrida entre `Completed` e `Dismiss`.
- Cancelamento da aplicação durante Prompt, distinguindo-o de `CancelledByUser`.

### 9.3 Testes de integração real (obrigatório para concluir M0.3)
Executar no ambiente do desenvolvedor, preferencialmente Zorin OS 18.2 com GNOME Keyring:
- Gravar credencial via `SetAsync`, ler via `GetAsync`, verificar igualdade.
- Reiniciar a aplicação, ler novamente → persiste.
- Deletar via `DeleteAsync`, ler → `NotFound`.
- Keyring bloqueado → `ServiceLocked` ou `ServiceUnavailable`, nunca plaintext.
- Duas gravações com mesmos atributos → `Duplicate` ou atualização via `SetSecret`.
- Serviço indisponível → `ServiceUnavailable`.

O teste real não precisa integrar a suíte automatizada nem exigir root. Entretanto, deve ser executado e documentado antes de considerar a milestone concluída.

**A abstração de testes deve permitir testar a implementação de Infrastructure, não apenas mockar `ICredentialStore`.**

Todos os testes unitários usam mock/abstração; não exigem root nem keyring configurado.

---

## 10. Riscos remanescentes

| Risco | Mitigação | Critério de aceitação |
|-------|-----------|----------------------|
| `CancellationToken` não propaga até cada chamada D-Bus individual | Documentar limitação; usar `ConnectAsync` com token; não prometer cancelamento remoto em chamada iniciada | Documentado no plano e na implementação |
| Prompt de desbloqueio requer interação do usuário | Fluxo completo de Prompt implementado; UI informa usuário | Fluxo de Prompt especificado |
| Erros D-Bus não tipificados granularmente | Mapear por exceção/mensagem; `UnexpectedFailure` como fallback | Mapeamento documentado na seção 4 |
| Múltiplos itens com mesmos atributos | `Duplicate`/`UnexpectedFailure`, não resolver silenciosamente | `Duplicate` em todos os três contratos |
| Object paths voláteis | Nunca usar como identificador permanente; buscar por atributos | Documentado |
| Sessão DH não suportada pelo serviço | `NotSupported` → falha explícita, nunca fallback `plain` | Tratado no plano |
| Corrida entre `Completed` e `Dismiss` no prompt | Tratar ambos; não falhar silenciosamente | Especificado na seção 3 |
| Eliminação completa do segredo da memória gerenciada não é garantida | Documentar limitação; limpar buffers mutáveis quando possível | Documentado |
| `CreateItem(replace=false)` não garante unicidade entre processos | Detectar duplicatas em operações subsequentes; nunca prometer prevenção | Documentado na seção 6 |
| Falhas de interoperabilidade com implementações diferentes do Secret Service | Testar com GNOME Keyring no ambiente do desenvolvedor | Teste de integração real |
| Compatibilidade criptográfica DH com o Secret Service | Validar com vetores de referência e interoperabilidade real | Testes criptográficos documentados |

---

## 11. Definition of Done (critérios objetivos)

- `dotnet build -c Release`: 0 erros.
- `dotnet test -c Release`: todos os testes unitários passando.
- `ICredentialStore` implementado em `NinjaSync.Infrastructure`, registrado no DI do `NinjaSync.Desktop`.
- Contratos em `NinjaSync.Core` sem dependências externas.
- Proxies gerados via `Tmds.DBus.Generator` a partir do XML oficial do Secret Service.
- Fluxo completo de Prompt implementado (criar proxy, registrar `Completed`, invocar `Prompt`, aguardar `Completed`, interpretar `dismissed`/`result`, validar, prosseguir).
- `SetAsync` como upsert (CreateItem `replace=false`, `SetSecret` para existente, `Duplicate` para múltiplos).
- Sessão criptográfica DH (`dh-ietf1024-sha256-aes128-cbc-pkcs7`) com `OpenSession`, `Close`, `NotSupported` tratado, nunca fallback `plain`.
- Parâmetros DH especificados: IETF Second Oakley Group 1024 bits, HKDF-SHA256, salt nulo, info vazio, chave AES-128, AES-CBC, PKCS#7, IV de 16 bytes, chaves públicas big-endian.
- Componente de negociação DH definido (recomendação: `BouncyCastle.Cryptography`).
- `CancelledByUser` distinguível de `ServiceLocked` e de `OperationCanceledException`.
- `SecretServiceAvailability.Locked` definido como coleção padrão bloqueada (não item específico).
- `UnexpectedFailure` sem dados sensíveis.
- Testes unitários determinísticos passando.
- **Teste de integração real com Secret Service executado e documentado** (obrigatório para concluir M0.3).
- Gravar/ler/deletar credencial funciona via Secret Service real (validação no ambiente do desenvolvedor).
- Serviço indisponível/bloqueado → erro explícito discriminado (nunca plaintext, nunca fallback silencioso).
- `CancellationToken` aceito no contrato; limitação de propagação documentada.
- Nenhuma credencial em JSON, arquivo de configuração ou log.
- `main` e `develop` intocados; trabalho em `feature/m0-3-credential-store`; sem push.

---

## 12. Estado do Git (confirmação)

- **Branch atual:** `feature/m0-3-credential-store`
- **Último commit em develop:** `4e2f189 merge: M0.2 Machine Identity into develop` (contém M0.1 e M0.2)
- **Working tree:** limpo
- **Push:** não realizado (não autorizado)
- **main:** intocada

---

## 13. Resumo das correções aplicadas nesta versão

| Ponto | Correção |
|-------|----------|
| 1. Sequência criptográfica | Fluxos detalhados para `CreateItem`, `SetSecret` e `GetSecret`, incluindo quando a criptografia e descriptografia ocorrem. |
| 2. Avaliação do BouncyCastle | Versão, classes concretas, parâmetros DH, interoperabilidade, licença, riscos e limitações documentados. |
| 3. Concorrência e duplicidade | Duplicidade preexistente vs concorrência entre instâncias claramente separadas. `replace=false` não garante unicidade. |
| 4. Classificação de erros | `IsLocked` → `ServiceLocked`; `AccessDenied` → `AccessDenied`; não classificar todo erro de acesso como bloqueio. |
| 5. Prompt e cancelamento | `CancelledByUser` = usuário dispensou; `OperationCanceledException` = aplicação cancelou via `CancellationToken`. Corrida entre `Completed` e `Dismiss` preserva a origem. |
| 6. Contratos públicos | Contrato `ICredentialStore` confirmado com `CancellationToken` em todas as operações. Cancelamento da aplicação lança `OperationCanceledException`. |

---

**Aguardando autorização expressa do Product Owner para iniciar a codificação de M0.3. Nenhum código será implementado nem pacote instalado sem essa autorização.**

**Parecer técnico: READY WITH EXPLICIT PO DECISIONS** — A especificação está completa, mas a implementação da negociação DH depende de confirmação sobre a biblioteca `BouncyCastle.Cryptography` (ou alternativa) antes de adicionar dependências ao projeto.
