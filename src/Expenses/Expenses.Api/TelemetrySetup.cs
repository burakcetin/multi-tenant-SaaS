using System.Diagnostics;
using Expenses.Infrastructure.Outbox;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Expenses.Api;

public static class TelemetrySetup
{
    // Log'lar Loki'ye, metrikler Prometheus'a, trace'ler Tempo'ya OTLP (HTTP) ile gönderilir; Grafana üçünü de okur.
    // Adres boşsa o sinyal kapalıdır.
    public static void AddTelemetry(this WebApplicationBuilder builder, string serviceName)
    {
        var logsEndpoint = builder.Configuration["Telemetry:LogsEndpoint"];
        var metricsEndpoint = builder.Configuration["Telemetry:MetricsEndpoint"];
        var tracesEndpoint = builder.Configuration["Telemetry:TracesEndpoint"];

        if (!string.IsNullOrWhiteSpace(logsEndpoint))
            builder.Logging.AddOpenTelemetry(options =>
            {
                options.SetResourceBuilder(ResourceBuilder.CreateDefault().AddService(serviceName));
                options.IncludeScopes = true; // CorrelationId scope'u log kaydına eklenir
                options.IncludeFormattedMessage = true;
                options.AddOtlpExporter(exporter =>
                {
                    exporter.Endpoint = new Uri(logsEndpoint);
                    exporter.Protocol = OtlpExportProtocol.HttpProtobuf;
                });
            });

        var telemetry = builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName));

        if (!string.IsNullOrWhiteSpace(metricsEndpoint))
            telemetry.WithMetrics(metrics => metrics
                // .NET'in hazır metrikleri: gelen istekler, giden HTTP çağrıları, CPU/bellek/GC, veritabanı komutları.
                .AddMeter("Microsoft.AspNetCore.Hosting", "System.Net.Http", "System.Runtime", "Npgsql")
                .AddOtlpExporter((exporter, reader) =>
                {
                    exporter.Endpoint = new Uri(metricsEndpoint);
                    exporter.Protocol = OtlpExportProtocol.HttpProtobuf;
                    reader.PeriodicExportingMetricReaderOptions.ExportIntervalMilliseconds = 10_000;
                }));

        if (!string.IsNullOrWhiteSpace(tracesEndpoint))
            telemetry.WithTracing(tracing => tracing
                .SetSampler(new ParentBasedSampler(new SkipOrphanClientSpans()))
                .AddAspNetCoreInstrumentation(options => options.Filter = IsWorthTracing)
                .AddHttpClientInstrumentation()
                // Npgsql: SQL komutları · RabbitMQ.Client.Publisher: mesaj yayını · Outbox: trace'in istekten yayına taşınması.
                .AddSource("Npgsql", "RabbitMQ.Client.Publisher", OutboxDispatcher.ActivitySourceName)
                .AddOtlpExporter(exporter =>
                {
                    exporter.Endpoint = new Uri(tracesEndpoint);
                    exporter.Protocol = OtlpExportProtocol.HttpProtobuf;
                }));
    }

    // Tarayıcının CORS ön isteği, health check, SignalR bağlantısı ve anahtar (JWKS) sorguları iş akışı değildir;
    // trace listesini doldurmasınlar.
    private static bool IsWorthTracing(HttpContext context)
        => !HttpMethods.IsOptions(context.Request.Method)
           && !context.Request.Path.StartsWithSegments("/health")
           && !context.Request.Path.StartsWithSegments("/hubs")
           && !context.Request.Path.StartsWithSegments("/.well-known");

    // Bir isteğe ya da mesaja bağlı olmayan giden çağrılar (2 saniyede bir outbox taraması, JWKS yenileme)
    // tek span'lik trace üretip listeyi doldurmasın. Sadece kök span'lere sorulur; bir isteğin içindeki çağrılar etkilenmez.
    private sealed class SkipOrphanClientSpans : Sampler
    {
        public override SamplingResult ShouldSample(in SamplingParameters parameters)
            => new(parameters.Kind == ActivityKind.Client ? SamplingDecision.Drop : SamplingDecision.RecordAndSample);
    }
}
