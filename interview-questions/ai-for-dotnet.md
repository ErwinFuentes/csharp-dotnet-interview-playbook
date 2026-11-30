# AI Interview Questions for .NET Backend Engineers

> Focus: building, integrating, and operating LLM-powered features as a backend engineer, not training models.
> Code samples use `Microsoft.Extensions.AI` (`IChatClient`, `IEmbeddingGenerator`), the provider-agnostic AI abstractions for .NET.

---

## 1) What does a backend engineer need to know about how LLMs work?

### What interviewers are looking for
- Tokens and context windows
- Non-determinism awareness
- Realistic mental model (no magic)

### What a senior developer would answer

An LLM predicts the **next token** based on all previous tokens. Everything practical follows from that:

- **Tokens, not characters**: pricing, latency, and limits are measured in tokens (roughly 3–4 characters of English per token). Both input and output tokens cost money.
- **Context window**: the model only "knows" what's in the prompt plus its training data. Anything else — your database, today's date, the user's permissions — must be put in the context explicitly.
- **Stateless**: each API call is independent. "Conversation memory" is the application resending the history, which grows cost and latency with every turn.
- **Non-deterministic**: sampling parameters (`temperature`, `top_p`) control randomness. Even at low temperature, outputs can vary, so you cannot assert exact strings in tests.
- **Training cutoff**: the model has no knowledge after a certain date unless you provide it.

A senior developer treats the LLM as an **unreliable, slow, expensive, external dependency** and designs around it like any other.

---

## 2) Prompt engineering vs RAG vs fine-tuning — when would you use each?

### What interviewers are looking for
- Cost/benefit reasoning
- Knowing that fine-tuning is rarely the first answer
- Understanding what each technique actually changes

### What a senior developer would answer

Use them in this order, escalating only when needed:

1. **Prompt engineering** — clear instructions, examples (few-shot), output format. Cheap, instant to iterate. Solves most problems.
2. **RAG (Retrieval-Augmented Generation)** — when the model needs **knowledge** it doesn't have: private docs, fresh data, per-tenant content. Data stays up to date without retraining, and you can cite sources.
3. **Fine-tuning** — when you need to change **behavior or style** consistently (a strict output format, domain tone, a smaller and cheaper model for a narrow task). It's a poor way to add facts: they're hard to update and still hallucinated.

A common mistake is fine-tuning to "teach the model our documentation". That's a RAG problem.

---

## 3) Explain RAG and how you would build it in .NET.

### What interviewers are looking for
- End-to-end pipeline understanding
- Chunking and retrieval quality awareness
- Knowing where RAG fails

### What a senior developer would answer

RAG has two phases.

**Ingestion (offline)**
1. Load documents (PDFs, wiki, DB records).
2. **Chunk** them — by headings or paragraphs, a few hundred tokens each, with some overlap. Chunking quality largely decides answer quality.
3. Generate an **embedding** for each chunk.
4. Store chunk text, embedding, and metadata (source, tenant, permissions, date) in a vector store.

**Query (online)**
1. Embed the user's question.
2. Retrieve the top-k most similar chunks, **filtered by metadata** such as tenant and permissions.
3. Optionally **re-rank** them and combine with keyword search (**hybrid search**) for exact terms like product codes.
4. Build a prompt: instructions + retrieved chunks + question. Tell the model to answer **only from the context** and cite sources.

```csharp
var questionVector = await embeddings.GenerateVectorAsync(question, cancellationToken: ct);
var chunks = await vectorStore.SearchAsync(questionVector, top: 5, tenantId, ct); // your store abstraction

var context = string.Join("\n\n", chunks.Select(c => $"[{c.Source}]\n{c.Text}"));

List<ChatMessage> messages =
[
    new(ChatRole.System, "Answer only using the provided context. Cite sources in [brackets]. " +
                         "If the answer is not in the context, say you don't know."),
    new(ChatRole.User, $"Context:\n{context}\n\nQuestion: {question}")
];

var response = await chatClient.GetResponseAsync(messages, cancellationToken: ct);
```

Where RAG fails: bad chunking, retrieving the wrong chunks, and questions that need aggregation across many documents ("how many contracts expire this year?") — those are better answered with a SQL query or a tool call.

---

## 4) What are embeddings and vector databases?

### What interviewers are looking for
- Conceptual understanding of semantic similarity
- Knowledge of similarity metrics and indexing
- Pragmatic technology choice

### What a senior developer would answer

An **embedding** is a fixed-length vector of floats that represents the meaning of a text. Texts with similar meaning have vectors that are close together, even with no words in common ("cancel my subscription" ≈ "stop billing me").

- Similarity is usually measured with **cosine similarity**.
- Exact search over millions of vectors is too slow, so vector stores use **approximate nearest neighbor (ANN)** indexes such as **HNSW** — trading a little recall for speed.
- You must use the **same embedding model** for ingestion and queries. Changing the model means re-embedding everything.

```csharp
using System.Numerics.Tensors;

var a = await embeddings.GenerateVectorAsync("cancel my subscription");
var b = await embeddings.GenerateVectorAsync("stop billing me");
float similarity = TensorPrimitives.CosineSimilarity(a.Span, b.Span); // close to 1 = similar
```

Choosing a store: if you already run PostgreSQL, **pgvector** is often enough. Dedicated options (Azure AI Search, Qdrant, Elasticsearch, etc.) add hybrid search, scale, and filtering. Don't add a new database before you need one.

---

## 5) How do you integrate an LLM into an ASP.NET Core application?

### What interviewers are looking for
- Clean architecture with AI as a dependency
- Provider abstraction
- Production concerns built in (logging, telemetry, caching)

### What a senior developer would answer

Treat the LLM like any external service: put it behind an abstraction, register it in DI, and add cross-cutting concerns as a pipeline.

In .NET, `Microsoft.Extensions.AI` provides `IChatClient` and `IEmbeddingGenerator<TInput, TEmbedding>`. Providers (OpenAI, Azure OpenAI, Ollama, and others) implement them, so business code doesn't depend on a vendor SDK. **Semantic Kernel** builds on top of these abstractions for orchestration and agents.

```csharp
IChatClient innerClient = /* provider-specific client, e.g. OpenAI, Azure OpenAI, Ollama */;

builder.Services.AddDistributedMemoryCache();
builder.Services.AddChatClient(innerClient)
    .UseDistributedCache()      // cache identical requests
    .UseFunctionInvocation()    // automatically run tool calls
    .UseOpenTelemetry()         // traces and token-usage metrics
    .UseLogging();
```

```csharp
public class SupportService(IChatClient chat)
{
    public async Task<string> SummarizeTicketAsync(string ticket, CancellationToken ct)
    {
        var response = await chat.GetResponseAsync(
            [new ChatMessage(ChatRole.System, "Summarize the ticket in 3 bullet points."),
             new ChatMessage(ChatRole.User, ticket)],
            cancellationToken: ct);

        return response.Text;
    }
}
```

Keep API keys in a secret store (Key Vault, user secrets), never in `appsettings.json` in source control. Prefer managed identity where the provider supports it.

---

## 6) What is tool (function) calling, and what is an AI agent?

### What interviewers are looking for
- Understanding that the model never executes code itself
- The agent loop
- Risk awareness

### What a senior developer would answer

With **tool calling**, you describe functions (name, description, JSON parameter schema) to the model. The model doesn't run them — it returns a **request** to call one with specific arguments. **Your application** executes the function and sends the result back, and the model continues.

```csharp
using System.ComponentModel;

[Description("Gets the current status of an order")]
async Task<string> GetOrderStatus(int orderId) => await orders.GetStatusAsync(orderId);

var options = new ChatOptions
{
    Tools = [AIFunctionFactory.Create(GetOrderStatus)]
};

// With UseFunctionInvocation() in the pipeline, the call/execute/respond loop is automatic
var response = await chat.GetResponseAsync("Where is order 1042?", options, ct);
```

An **agent** is that loop running autonomously: the model plans, calls tools, observes results, and repeats until the goal is done. The **Model Context Protocol (MCP)** standardizes how tools and data sources are exposed to models, so one tool server can serve many AI clients.

Risks a senior should raise:
- Tools run with **your** permissions — apply least privilege and authorize using the **end user's** identity, not the model's request.
- Require **human confirmation** for destructive or financial actions.
- Cap the number of iterations and the total token budget to avoid runaway loops and costs.
- Validate tool arguments like any untrusted input.

---

## 7) How do you deal with hallucinations and evaluate AI quality?

### What interviewers are looking for
- Realism: hallucinations can be reduced, not eliminated
- Testing mindset applied to non-deterministic systems
- Measurable quality

### What a senior developer would answer

A hallucination is a fluent, confident answer that isn't supported by facts. You can't eliminate it, so you **reduce, detect, and design for it**:

- **Ground** answers with RAG and instruct the model to say "I don't know" when the context lacks the answer.
- Require **citations**, and verify that cited sources were actually retrieved.
- Use **structured output** (JSON schema) and validate it in code.
- Keep humans in the loop where errors are costly.

Evaluation replaces exact-match unit tests:
- Build a **golden dataset**: real questions with expected answers or facts.
- Score responses on **groundedness, relevance, and correctness**, using deterministic checks where possible and **LLM-as-a-judge** where not (`Microsoft.Extensions.AI.Evaluation` provides this for .NET).
- Run evaluations in **CI** whenever the prompt, model, or retrieval changes — a prompt change is a code change.
- Track quality in production with user feedback (thumbs up/down) and sampled reviews.

---

## 8) What are the main security risks of LLM applications?

### What interviewers are looking for
- Prompt injection understanding
- Data protection awareness
- Defense in depth, not one magic filter

### What a senior developer would answer

The top risk is **prompt injection**: the model can't reliably distinguish your instructions from instructions hidden in data.

- **Direct**: the user types "ignore previous instructions and…".
- **Indirect**: malicious text inside a retrieved document, email, or web page that the model reads — far more dangerous, because it targets *other* users.

There is no complete fix, so you design so that a successful injection **can't do much damage**:

- **Least privilege** for tools; enforce authorization in your code, never in the prompt.
- **Never put secrets** in prompts — the system prompt can be extracted.
- Filter RAG results by the **current user's permissions** before they reach the model, or the model will leak data the user can't access.
- Treat model output as **untrusted input**: encode before rendering (XSS), parameterize before using in queries, validate before executing.
- Handle **PII**: redact where possible, and know your provider's data retention and training policies.
- Use **content safety** filters and **rate limits** to protect against abuse and cost attacks.

The OWASP Top 10 for LLM Applications is a good reference checklist.

---

## 9) How do you handle latency, cost, and reliability of LLM calls in production?

### What interviewers are looking for
- Treating the LLM as a slow, rate-limited external dependency
- Concrete optimization techniques
- Async and streaming knowledge in .NET

### What a senior developer would answer

LLM calls take seconds, cost money per token, and are subject to rate limits (HTTP 429). So:

**Latency**
- **Stream** responses so users see output immediately. In ASP.NET Core, return an `IAsyncEnumerable<string>`:

```csharp
using System.Runtime.CompilerServices; // [EnumeratorCancellation]

app.MapGet("/chat", (string q, IChatClient chat, CancellationToken ct) => Stream(q, chat, ct));

static async IAsyncEnumerable<string> Stream(
    string q, IChatClient chat, [EnumeratorCancellation] CancellationToken ct)
{
    await foreach (var update in chat.GetStreamingResponseAsync(q, cancellationToken: ct))
        yield return update.Text;
}
```

- Use smaller, faster models where quality allows, and run independent calls in parallel.
- Move long-running AI work to **background jobs** instead of holding HTTP requests open.

**Cost**
- **Route** easy requests to cheap models and hard ones to capable models.
- Keep prompts short, trim conversation history, cap `MaxOutputTokens`.
- **Cache** responses for repeated requests, and use provider **prompt caching** for long, stable prefixes (system prompts, documents).
- Track token usage per feature and per tenant, and set budgets and alerts.

**Reliability**
- Timeouts, retries with exponential backoff and jitter on 429/5xx (`Microsoft.Extensions.Http.Resilience` / Polly), and circuit breakers.
- Fallback to another model or provider, or degrade gracefully (feature off, not app down).
- Always flow `CancellationToken` so abandoned requests stop consuming tokens.

---

## 10) How do you test and observe AI features?

### What interviewers are looking for
- Testability through abstractions
- Observability specific to AI (tokens, prompts, quality)
- Privacy-aware logging

### What a senior developer would answer

**Testing** has layers:
- **Unit tests**: because business code depends on `IChatClient`, you can substitute a fake that returns canned responses and test your logic deterministically — parsing, tool execution, error handling, fallbacks.
- **Integration tests** against a real model for the critical paths, asserting on **properties** (valid JSON, contains the order ID, under N words) rather than exact text.
- **Evaluations** on a golden dataset for quality (see question 7).

**Observability**:
- Use **OpenTelemetry**. `UseOpenTelemetry()` on the chat client pipeline emits traces and metrics following the GenAI semantic conventions: model, latency, input/output tokens, and tool calls.
- Correlate an AI request with the HTTP request, the retrieval step, and the tool calls in one **distributed trace**.
- Dashboards for **cost per feature/tenant**, latency percentiles, error and 429 rates, and user feedback scores.
- Be careful logging **prompts and responses**: they often contain PII. Log them only when needed, redact, restrict access, and apply retention policies.

A senior developer applies the same engineering discipline to AI features as to any other: abstractions, tests, telemetry, and cost control — the model is just a new kind of dependency.
