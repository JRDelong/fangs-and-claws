// Assets/Scripts/App/MonsterSpriteAssembler.cs
using System;
using System.Collections.Generic;
using Godot;
using PortalMonster.Core;

namespace PortalMonster.App
{
    public enum RigSocket
    {
        Tail,
        Back,
        Limb,
        Head,
        Aura
    }

    public partial class MonsterSpriteAssembler : Node2D
    {
        [Export] public NodePath BodySpritePath { get; set; } = "BodySprite";
        [Export] public NodePath TailSocketPath { get; set; } = "TailSocket";
        [Export] public NodePath BackSocketPath { get; set; } = "BackSocket";
        [Export] public NodePath LimbSocketPath { get; set; } = "LimbSocket";
        [Export] public NodePath HeadSocketPath { get; set; } = "HeadSocket";
        [Export] public NodePath AuraSocketPath { get; set; } = "AuraSocket";

        private const string BodyFolder = "res://Art/Monsters/Bodies";
        private const string TraitFolder = "res://Art/Monsters/Traits";

        private static readonly Dictionary<string, (RigSocket Socket, int ZOrder)> TraitSocketMap =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["tail"] = (RigSocket.Tail, -1),
                ["wings"] = (RigSocket.Back, -1),
                ["natural_armor"] = (RigSocket.Back, 1),
                ["thick_hide"] = (RigSocket.Back, 1),
                ["claws"] = (RigSocket.Limb, 1),
                ["extra_limbs"] = (RigSocket.Limb, 1),
                ["horns"] = (RigSocket.Head, 2),
                ["fangs"] = (RigSocket.Head, 2),
                ["spellcasting_organ"] = (RigSocket.Aura, 3),
                ["core_furnace"] = (RigSocket.Aura, 3),
                ["core_resonance"] = (RigSocket.Aura, 3),
                ["terrifying_presence"] = (RigSocket.Aura, 3)
            };

        private Sprite2D _bodySprite = null!;
        private readonly Dictionary<RigSocket, Marker2D> _sockets = new();
        private readonly List<Sprite2D> _spawnedOverlays = new();

        public override void _Ready()
        {
            _bodySprite = GetNode<Sprite2D>(BodySpritePath);
            _sockets[RigSocket.Tail] = GetNode<Marker2D>(TailSocketPath);
            _sockets[RigSocket.Back] = GetNode<Marker2D>(BackSocketPath);
            _sockets[RigSocket.Limb] = GetNode<Marker2D>(LimbSocketPath);
            _sockets[RigSocket.Head] = GetNode<Marker2D>(HeadSocketPath);
            _sockets[RigSocket.Aura] = GetNode<Marker2D>(AuraSocketPath);
        }

        public void ApplyMonster(
            CreatedMonster monster,
            MonsterFamilyDef family,
            SizeCategory currentSize,
            ChassisType currentChassis,
            Color? bodyTint = null)
        {
            ClearOverlays();

            Texture2D? bodyTex =
                TryLoadTexture($"{BodyFolder}/{family.FamilyId.ToLowerInvariant()}.png") ??
                TryLoadTexture($"{BodyFolder}/chassis_{currentChassis.ToString().ToLowerInvariant()}.png");

            _bodySprite.Texture = bodyTex;
            _bodySprite.SelfModulate = bodyTint ?? GetDefaultCreatureTint(family.CreatureType);
            Scale = Vector2.One * GetSizeScale(currentSize);

            foreach (string traitId in monster.TraitIds)
            {
                if (!TraitSocketMap.TryGetValue(traitId, out var placement))
                    continue;

                Texture2D? overlayTex = TryLoadTexture($"{TraitFolder}/{traitId.ToLowerInvariant()}.png");
                if (overlayTex == null)
                    continue;

                var overlay = new Sprite2D
                {
                    Name = $"Trait_{traitId}",
                    Texture = overlayTex,
                    ZIndex = placement.ZOrder,
                    SelfModulate = placement.Socket == RigSocket.Aura
                        ? Colors.White
                        : _bodySprite.SelfModulate
                };

                _sockets[placement.Socket].AddChild(overlay);
                _spawnedOverlays.Add(overlay);
            }
        }

        public void ClearOverlays()
        {
            foreach (Sprite2D overlay in _spawnedOverlays)
            {
                if (IsInstanceValid(overlay))
                    overlay.QueueFree();
            }
            _spawnedOverlays.Clear();
        }

        private static Texture2D? TryLoadTexture(string resPath) =>
            ResourceLoader.Exists(resPath) ? GD.Load<Texture2D>(resPath) : null;

        private static float GetSizeScale(SizeCategory size) => size switch
        {
            SizeCategory.Tiny => 0.75f,
            SizeCategory.Small => 0.90f,
            SizeCategory.Medium => 1.00f,
            SizeCategory.Large => 1.20f,
            SizeCategory.Huge => 1.40f,
            _ => 1.00f
        };

        private static Color GetDefaultCreatureTint(string creatureType) =>
            creatureType.ToLowerInvariant() switch
            {
                "dragon" => new Color(0.85f, 0.35f, 0.28f),
                "beast" => new Color(0.62f, 0.52f, 0.44f),
                "humanoid" => new Color(0.46f, 0.68f, 0.36f),
                "ooze" => new Color(0.36f, 0.84f, 0.56f),
                "undead" => new Color(0.82f, 0.82f, 0.76f),
                "aberration" => new Color(0.62f, 0.40f, 0.86f),
                "giant" => new Color(0.58f, 0.54f, 0.50f),
                "celestial" => new Color(0.98f, 0.90f, 0.58f),
                _ => Colors.White
            };
    }
}
