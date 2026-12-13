using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using NonBoxingUnions.Shared;
using System.Text;

namespace NonBoxingUnions.Generators;

[Generator]
internal sealed class NonBoxingUnionGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(GeneratorHelpers.RegisterPostInitializationOutput);

        RegisterSourceOutput(context, context.SyntaxProvider.ForAttributeWithMetadataName(
                $"{Constants.AttributeNamespace}.{Constants.AttributeName}",
                predicate: static (node, _) => node is StructDeclarationSyntax,
                transform: static (ctx, _) =>
                {
                    AttributeData attribute = ctx.Attributes[0];
                    INamedTypeSymbol typeSymbol = (INamedTypeSymbol)ctx.TargetSymbol;

                    bool disableStructPacking = (bool?)attribute.NamedArguments.FirstOrDefault(n => n.Key == Constants.EnableStructPacking).Value.Value ?? false;
                    bool enableStrictValueTypeMatching = (bool?)attribute.NamedArguments.FirstOrDefault(n => n.Key == Constants.EnableStrictTypeCheck).Value.Value ?? false;
                    return Helpers.GetTypeModelForUnion(attribute, typeSymbol, ctx.SemanticModel.Compilation, disableStructPacking, enableStrictValueTypeMatching);
                }));

        for (int generic = 1; generic <= 16; ++generic)
        {
            RegisterSourceOutput(context, context.SyntaxProvider.ForAttributeWithMetadataName(
                $"{Constants.AttributeNamespace}.{Constants.AttributeName}`{generic}",
                predicate: static (node, _) => node is StructDeclarationSyntax,
                transform: static (ctx, _) =>
                {
                    AttributeData attribute = ctx.Attributes[0];
                    INamedTypeSymbol typeSymbol = (INamedTypeSymbol)ctx.TargetSymbol;

                    bool enableStructPacking = (bool?)attribute.NamedArguments.FirstOrDefault(n => n.Key == Constants.EnableStructPacking).Value.Value ?? false;
                    bool enableStrictValueTypeMatching = (bool?)attribute.NamedArguments.FirstOrDefault(n => n.Key == Constants.EnableStrictTypeCheck).Value.Value ?? false;
                    return Helpers.GetTypeModelForUnion(attribute, typeSymbol, ctx.SemanticModel.Compilation, enableStructPacking, enableStrictValueTypeMatching);
                }));
        }
    }

    private static void RegisterSourceOutput(IncrementalGeneratorInitializationContext context, IncrementalValuesProvider<TypeModel> declarations)
    {
        context.RegisterSourceOutput(declarations, static (spc, source) =>
        {
            if (!ModelVerification.IsModelValid(source, null, out _))
                return;

            CodeBuilder cb = new(source.Namespace);
            foreach (ContainingType type in source.ContainingTypes)
            {
                string parentKind = (type.Type, type.Qualifiers.HasFlag(TypeDeclarationQualifiers.Record)) switch
                {
                    (FieldType.Interface, _) => "interface",
                    (FieldType.Class, true) => "record",
                    (FieldType.Class, false) => "class",
                    (FieldType.Struct, false) => "struct",
                    (FieldType.Struct, true) => "record struct",
                    _ => ""
                };

                cb.AppendLine($"partial {parentKind} {type.FullName}");
                cb.AppendLine("{");
                cb.Indent();
            }

            cb.AppendLine("#pragma warning disable CS0693");
            cb.AppendLine("#pragma warning disable CS0162");
            cb.AppendLine("#pragma warning disable CS0219");
            cb.AppendLine("#pragma warning disable CS0414");
            cb.AppendLine("#pragma warning disable CS0649");
            cb.AppendLine("#pragma warning disable CS1591");
            cb.AppendLine("#pragma warning disable CS8618");

            cb.AppendUnionAttribute();
            cb.AppendGeneratedCodeAttribute();
            using (cb.WriteBlock($"readonly partial struct {source.FullName} : global::System.Runtime.CompilerServices.IUnion"))
            {
                UnionMemberHelpers.AppendFieldDeclarations(cb, source);
                cb.AppendLine();
                UnionMemberHelpers.AppendConstructors(cb, source);
                cb.AppendLine();
                UnionMemberHelpers.AppendHasValue(cb, source.Parameters.AsImmutableArray());
                cb.AppendLine();
                UnionMemberHelpers.AppendValueProperty(cb, source.Parameters.AsImmutableArray());
                cb.AppendLine();
                UnionMemberHelpers.AppendTryGetValues(cb, source);
                cb.AppendLine();
                UnionMemberHelpers.AppendEnumDeclaration(cb, source.Parameters.AsImmutableArray());

                if (source.Parameters.Any(t => t.TypeInfo.Type is FieldType.Unmanaged))
                {
                    cb.AppendLine();
                    UnionMemberHelpers.AppendEnclosedStruct(cb, source);
                }
            }

            foreach (ContainingType _ in source.ContainingTypes)
            {
                cb.UnIndent();
                cb.AppendLine("}");
            }

            if (!source.EnableStrictValueTypeMatching)
            {
                cb.AppendLine();
                cb.AppendGeneratedCodeAttribute();
                UnionMemberHelpers.WriteValueConverter(cb, source.Parameters.AsImmutableArray());
            }
            cb.AppendLine("#pragma warning restore CS8618");
            cb.AppendLine("#pragma warning restore CS1591");
            cb.AppendLine("#pragma warning restore CS0649");
            cb.AppendLine("#pragma warning restore CS0414");
            cb.AppendLine("#pragma warning restore CS0219");
            cb.AppendLine("#pragma warning restore CS0162");
            cb.AppendLine("#pragma warning restore CS0693");

            spc.AddSource($"{GetFileHintName(source)}", SourceText.From(cb.ToString(), Encoding.UTF8));
        });
    }

    private static string GetFileHintName(TypeModel source)
    {
        StringBuilder sb = new();

        if (!string.IsNullOrEmpty(source.Namespace))
            sb.Append($"{source.Namespace!.Replace("@", "{at}")}.");

        foreach (ContainingType type in source.ContainingTypes)
            sb.Append($"{type.FullName.Replace('<', '{').Replace('>', '}').Replace("@", "{at}")}.");

        sb.Append(source.FullName.Replace('<', '{').Replace('>', '}').Replace("@", "{at}"));

        return $"{sb}.g.cs";
    }
}
