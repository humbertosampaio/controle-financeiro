namespace ControleFinanceiro.AppHost.Resources;

internal static class ServidorSeqExtensions
{
    private const string Nome = "seq";

    extension(IDistributedApplicationBuilder builder)
    {
        /// <summary>
        /// O Seq local, que recebe o log do servidor MCP e do agente. Persistente e com porta fixa, como o Postgres:
        /// continua no ar com o AppHost parado, e os processos que não sobem pelo AppHost o acham sempre no mesmo endereço.
        /// </summary>
        internal IResourceBuilder<SeqResource> AddServidorSeq()
        {
            IResourceBuilder<ParameterResource> seqAdminPassword = builder.AddParameter("SeqAdminPassword", secret: true);

            if (!int.TryParse(builder.Configuration["Seq:ContainerPort"], out int containerPort))
                throw new InvalidOperationException("Configuração da porta do container do Seq inválida.");

            if (!int.TryParse(builder.Configuration["Seq:HostPort"], out int hostPort))
                throw new InvalidOperationException("Configuração da porta do host do Seq inválida.");

            string? volumeTarget = builder.Configuration["Seq:VolumeTarget"];
            if (volumeTarget is null)
                throw new InvalidOperationException("Configuração do diretório do volume do Seq inválida.");

            return builder
                .AddSeq(Nome, seqAdminPassword)
                .WithImageRegistry(SeqImagem.Registro)
                .WithImage(SeqImagem.Imagem)
                .WithImageTag(SeqImagem.Tag)
                .WithContainerName(Nome)
                .WithContainerRuntimeArgs(ProjetoCompose.Labels(Nome))
                .WithEndpoint(
                    "http",
                    endpoint =>
                    {
                        endpoint.Port = hostPort;
                        endpoint.TargetPort = containerPort;
                        endpoint.IsProxied = false;
                    })
                .WithVolume("seq-volume", volumeTarget)
                .WithLifetime(ContainerLifetime.Persistent);
        }
    }
}
