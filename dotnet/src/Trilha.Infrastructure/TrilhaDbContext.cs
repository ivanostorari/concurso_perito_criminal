// =====================================================================================================
// TrilhaDbContext.cs — Mapeamento das entidades para o banco (EF Core)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   Um DbSet por tabela; em OnModelCreating: nomes de tabela em snake_case, índices únicos (e-mail,
//   matrícula aluno+curso, código do certificado...), enums gravados como texto, listas/dicionários como
//   JSON e conversão de datas para UTC ao ler do SQLite.
// QUANDO MEXER AQUI: entidade nova → DbSet + configuração aqui. Em produção, gere uma migração.
// =====================================================================================================
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Trilha.Domain;

namespace Trilha.Infrastructure;

public class TrilhaDbContext(DbContextOptions<TrilhaDbContext> options) : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<TokenRedefinicao> TokensRedefinicao => Set<TokenRedefinicao>();
    public DbSet<Curso> Cursos => Set<Curso>();
    public DbSet<Modulo> Modulos => Set<Modulo>();
    public DbSet<Aula> Aulas => Set<Aula>();
    public DbSet<Material> Materiais => Set<Material>();
    public DbSet<Matricula> Matriculas => Set<Matricula>();
    public DbSet<ProgressoAula> ProgressoAulas => Set<ProgressoAula>();
    public DbSet<SessaoEstudo> SessoesEstudo => Set<SessaoEstudo>();
    public DbSet<Questionario> Questionarios => Set<Questionario>();
    public DbSet<Questao> Questoes => Set<Questao>();
    public DbSet<Tentativa> Tentativas => Set<Tentativa>();
    public DbSet<Topico> Topicos => Set<Topico>();
    public DbSet<Resposta> Respostas => Set<Resposta>();
    public DbSet<Certificado> Certificados => Set<Certificado>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        // Enums gravados como texto: o banco fica legível e igual ao da versão Python
        b.Properties<Papel>().HaveConversion<string>();
        b.Properties<StatusCurso>().HaveConversion<string>();
        b.Properties<TipoAula>().HaveConversion<string>();
        b.Properties<TipoQuestionario>().HaveConversion<string>();
        b.Properties<StatusTentativa>().HaveConversion<string>();

        // SQLite não guarda fuso: tudo é gravado em UTC e lido de volta marcado como UTC,
        // para o JSON sair com "Z" e o app calcular cronômetros corretamente
        b.Properties<DateTime>().HaveConversion<DataUtcConverter>();
        b.Properties<DateTime?>().HaveConversion<DataUtcNulavelConverter>();
    }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<Usuario>(e =>
        {
            e.ToTable("usuarios");
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Nome).HasMaxLength(120);
            e.Property(u => u.Email).HasMaxLength(180);
        });

        mb.Entity<TokenRedefinicao>(e =>
        {
            e.ToTable("tokens_redefinicao");
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.Property(t => t.TokenHash).HasMaxLength(64);
            e.HasOne(t => t.Usuario).WithMany().HasForeignKey(t => t.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<Curso>(e =>
        {
            e.ToTable("cursos");
            e.Ignore(c => c.Aulas); // propriedade calculada
            e.Property(c => c.Titulo).HasMaxLength(160);
            e.HasIndex(c => c.Categoria);
            e.HasOne(c => c.Professor).WithMany().HasForeignKey(c => c.ProfessorId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(c => c.Modulos).WithOne(m => m.Curso).HasForeignKey(m => m.CursoId);
            e.HasMany(c => c.Materiais).WithOne(m => m.Curso).HasForeignKey(m => m.CursoId);
            e.HasMany(c => c.Questionarios).WithOne(q => q.Curso).HasForeignKey(q => q.CursoId);
        });

        mb.Entity<Modulo>(e =>
        {
            e.ToTable("modulos");
            e.HasMany(m => m.Aulas).WithOne(a => a.Modulo).HasForeignKey(a => a.ModuloId);
        });

        mb.Entity<Aula>().ToTable("aulas");

        mb.Entity<Material>(e =>
        {
            e.ToTable("materiais");
            e.HasOne<Aula>().WithMany().HasForeignKey(m => m.AulaId).OnDelete(DeleteBehavior.SetNull);
        });

        mb.Entity<Matricula>(e =>
        {
            e.ToTable("matriculas");
            e.HasIndex(m => new { m.AlunoId, m.CursoId }).IsUnique();
            e.HasOne(m => m.Aluno).WithMany().HasForeignKey(m => m.AlunoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(m => m.Curso).WithMany().HasForeignKey(m => m.CursoId);
            e.HasMany(m => m.AulasConcluidas).WithOne().HasForeignKey(p => p.MatriculaId);
        });

        mb.Entity<ProgressoAula>(e =>
        {
            e.ToTable("progresso_aulas");
            e.HasIndex(p => new { p.MatriculaId, p.AulaId }).IsUnique();
            e.HasOne<Aula>().WithMany().HasForeignKey(p => p.AulaId);
        });

        mb.Entity<SessaoEstudo>(e =>
        {
            e.ToTable("sessoes_estudo");
            e.HasIndex(s => new { s.MatriculaId, s.AulaId });
            e.HasOne(s => s.Matricula).WithMany().HasForeignKey(s => s.MatriculaId);
            e.HasOne<Aula>().WithMany().HasForeignKey(s => s.AulaId);
        });

        mb.Entity<Questionario>(e =>
        {
            e.ToTable("questionarios");
            e.HasMany(q => q.Questoes).WithOne().HasForeignKey(q => q.QuestionarioId);
        });

        // List<string> vira coluna JSON automaticamente (coleções primitivas, EF Core 8+)
        mb.Entity<Questao>().ToTable("questoes");

        var opcoesJson = new JsonSerializerOptions();
        mb.Entity<Tentativa>(e =>
        {
            e.ToTable("tentativas");
            e.HasOne(t => t.Questionario).WithMany().HasForeignKey(t => t.QuestionarioId);
            e.HasOne<Usuario>().WithMany().HasForeignKey(t => t.AlunoId).OnDelete(DeleteBehavior.Restrict);
            e.Property(t => t.Respostas)
                .HasConversion(
                    d => JsonSerializer.Serialize(d, opcoesJson),
                    s => JsonSerializer.Deserialize<Dictionary<int, int>>(s, opcoesJson) ?? new Dictionary<int, int>())
                .Metadata.SetValueComparer(new ValueComparer<Dictionary<int, int>>(
                    (a, b) => a!.Count == b!.Count && !a.Except(b).Any(),
                    d => d.Aggregate(0, (h, kv) => HashCode.Combine(h, kv.Key, kv.Value)),
                    d => new Dictionary<int, int>(d)));
        });

        mb.Entity<Topico>(e =>
        {
            e.ToTable("topicos");
            e.HasOne(t => t.Autor).WithMany().HasForeignKey(t => t.AutorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Curso>().WithMany().HasForeignKey(t => t.CursoId);
            e.HasOne<Aula>().WithMany().HasForeignKey(t => t.AulaId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(t => t.Respostas).WithOne(r => r.Topico).HasForeignKey(r => r.TopicoId);
        });

        mb.Entity<Resposta>(e =>
        {
            e.ToTable("respostas");
            e.HasOne(r => r.Autor).WithMany().HasForeignKey(r => r.AutorId).OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<Certificado>(e =>
        {
            e.ToTable("certificados");
            e.HasIndex(c => c.Codigo).IsUnique();
            e.HasIndex(c => c.MatriculaId).IsUnique();
            e.Property(c => c.Codigo).HasMaxLength(20);
            e.HasOne(c => c.Matricula).WithMany().HasForeignKey(c => c.MatriculaId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public sealed class DataUtcConverter() : ValueConverter<DateTime, DateTime>(
    v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

public sealed class DataUtcNulavelConverter() : ValueConverter<DateTime?, DateTime?>(
    v => v == null ? v : (v.Value.Kind == DateTimeKind.Utc ? v : v.Value.ToUniversalTime()),
    v => v == null ? v : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc));
