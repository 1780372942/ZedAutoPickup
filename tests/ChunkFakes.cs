using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityEngine
{
    public readonly record struct Vector2Int(int x,int y);
}

public class BasicChunk
{
    public bool initCompleted=true,active=true,tearingDown,awaitingDeactivation,loading;
    public bool ready=true,current=true;
    public ChunkData chunkData=new();
}

public class MapController
{
    public static MapController instance=new();
    public Dictionary<Vector2Int,BasicChunk> chunks=new();
    public int reads;

    // Synthetic tiles. Test setup and native removal do not count as scanner queries.
    static Vector2Int Tile(float x,float y)=>new((int)MathF.Floor(x/32),(int)MathF.Floor(y/32));
    public static Vector2Int TileOf(BasicItem item)
    {
        var p=item.transform.position;
        return Tile(p.x,p.y);
    }
    public Vector2Int GetChunkCoordinateByPosition(Vector2 p)
    {
        reads++;
        return Tile(p.x,p.y);
    }
    public BasicChunk GetChunkByCoordinate(Vector2Int coord)
    {
        reads++;
        return chunks.GetValueOrDefault(coord);
    }
    public bool IsChunkCoordinateActive(Vector2Int coord)=>GetChunkByCoordinate(coord)?.active==true;
    public bool IsChunkInstanceTearingDown(Vector2Int coord)=>GetChunkByCoordinate(coord)?.tearingDown==true;
    public bool IsChunkAwaitingDeactivation(Vector2Int coord)=>GetChunkByCoordinate(coord)?.awaitingDeactivation==true;
    public bool IsChunkCoordinateLoading(Vector2Int coord)=>GetChunkByCoordinate(coord)?.loading==true;
    public bool IsChunkReady(Vector2Int coord)=>GetChunkByCoordinate(coord)?.ready==true;
    public bool IsChunkStillActive(ChunkData data,BasicChunk chunk)=>
        chunk.current && chunk.active && chunk.chunkData==data && chunks.ContainsValue(chunk);
    public void RemoveGroundItem(BasicItem item)
    {
        var data=chunks.GetValueOrDefault(TileOf(item))?.chunkData;
        if(data!=null && data.groundItemList.Remove(item))
            data.groundItemdataList.Remove(item.itemData);
    }
}
