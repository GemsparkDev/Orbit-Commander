using Microsoft.Xna.Framework;
using OrbitCommander.Core;
using OrbitCommander.Particles;
using System;
using OrbitCommander.Entities;
using Microsoft.Xna.Framework.Graphics;

namespace OrbitCommander.Components;
public class PlanetSprite(Entity _entity, float radius) : IComponent
{
    public void Draw(SpriteBatch _spriteBatch)
    {
        if(radius <= 0)
        {
            return;
        }
        float ySize = 0.5f;
        if(UI.IsMap)
        {
            ySize = 3f;
        }
        float increment = MathF.Tau / MathF.Round(MathF.Sqrt(radius) * 2);
        for (float angle = 0; angle < MathF.Tau; angle += increment)
        {
            _spriteBatch.Draw(Assets.Get(Sprites.Dot), _entity.Position + Util.ToUnitVector(angle) * radius, null, _entity.Color, angle, Assets.DimsOf(Sprites.Dot)/2, new Vector2(radius * increment / 2 + 1, ySize), 0, 0);
        }
        var v1 = Vector2.Normalize(new Vector2(1, -1));
        for(float i = 10 * ySize; i <= radius; i+= 20 * ySize)
        {
            float x = i / (radius);
            float lerp = MathF.Sqrt(1 - x * x);
            _spriteBatch.Draw(Assets.Get(Sprites.Dot), _entity.Position + v1 * i, null, _entity.Color * 0.2f, MathF.PI/4, Assets.DimsOf(Sprites.Dot) / 2, new Vector2(radius * lerp, ySize), 0, 0);
            //_spriteBatch.Draw(Assets.Get(Sprites.Dot), _entity.Position + v2 * i, null, _entity.Color, -MathF.PI / 4, Assets.DimsOf(Sprites.Dot) / 2, new Vector2(radius * lerp, ySize), 0, 0);
            _spriteBatch.Draw(Assets.Get(Sprites.Dot), _entity.Position - v1 * i, null, _entity.Color * 0.2f, MathF.PI / 4, Assets.DimsOf(Sprites.Dot) / 2, new Vector2(radius * lerp, ySize), 0, 0);
            //_spriteBatch.Draw(Assets.Get(Sprites.Dot), _entity.Position - v2 * i, null, _entity.Color, -MathF.PI / 4, Assets.DimsOf(Sprites.Dot) / 2, new Vector2(radius * lerp, ySize), 0, 0);
        }
    }
}
