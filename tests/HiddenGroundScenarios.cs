using System;
using System.Linq;
using ZedZone.Net;

internal static partial class Scenarios
{
    static BasicChunk RegisterGround(BasicItem item,bool hidden=true)
    {
        var chunks=MapController.instance.chunks;
        var key=MapController.TileOf(item);
        if(!chunks.TryGetValue(key,out var chunk))chunks[key]=chunk=new();
        chunk.chunkData.groundItemList.Add(item);
        chunk.chunkData.groundItemdataList.Add(item.itemData);
        if(hidden)
        {
            // A stationary exterior drop disappears from activeObjects in the cabin.
            ground.Remove(item);
            item.gameObject.activeSelf=item.gameObject.activeInHierarchy=false;
            item.isStandHidden=false;
            item.gameObject.AddComponent<DropEffect>().onGround=true;
        }
        return chunk;
    }
    static bool Registered(BasicChunk chunk,BasicItem item)=>
        chunk.chunkData.groundItemList.Contains(item) && chunk.chunkData.groundItemdataList.Contains(item.itemData);

    static void HiddenGroundScenarios()
    {
        Restart();
        var wood=Drop(n:3);var source=RegisterGround(wood);
        var ignoredVisible=Drop(220,"Food");
        bool Untouched()=>MapController.instance.reads==0 && gc.removeCalls==0 && wood.pickupCalls==0 &&
            bag.itemList.Count==0 && box.itemList.Count==0 && Registered(source,wood);
        F4();Step();
        Check(Untouched(),"步行不查询区块，也不拾取区块内隐藏的掉落");
        Board();Step(1);
        Check(Untouched(),"驾驶位不查询区块，也不拾取区块内隐藏的掉落");
        if(!WithRV)return;

        ground.Remove(ignoredVisible);
        source.loading=true;
        Check(MapController.instance.IsChunkCoordinateLoading(MapController.TileOf(wood)) &&
            MapController.instance.IsChunkReady(MapController.TileOf(wood)),"复现实机同时报告正在加载和已就绪");
        Leave();VehicleState(inside:true);Step(1);
        Check(MapController.instance.reads>0 && ground.Count==0 && wood.pickupCalls==0 && gc.removeCalls==1 &&
            box.itemList.Count==1 && box.itemList[0].itemId==0 && box.itemList[0].itemNumberFloat==3 &&
            bag.itemList.Count==0 && source.chunkData.groundItemList.Count==0 && source.chunkData.groundItemdataList.Count==0,
            "单机进舱后活动列表为空也能拾取整组木材，原生移除同时清空区块两份记录");
        Step(3);
        Check(gc.removeCalls==1 && box.itemList.Single().itemNumberFloat==3,"超过冷却时间后不会重复拾取区块物品");

        Restart();VehicleState(inside:true);
        p.transform.position=new(100,0);car.m_rigidbody=new();car.m_rigidbody.transform.position=new(33,0);
        var old=Drop();var oldChunk=RegisterGround(old);
        var interior=Drop(x:101);var insideChunk=RegisterGround(interior);
        var near=Drop(x:31,n:2);RegisterGround(near);
        var visible=Drop(2,x:35);var outside=RegisterGround(visible,hidden:false);
        var ignored=Drop(220,"Food",x:36);RegisterGround(ignored);
        F4();Step(3);
        Check(box.itemList.Count==2 && box.itemList.Sum(i=>i.itemNumberFloat)==3 &&
            box.itemList.Any(i=>i.itemId==0 && i.itemNumberFloat==2) && box.itemList.Any(i=>i.itemId==2) &&
            gc.removeCalls==2 && bag.itemList.Count==0 && ground.Count==0 &&
            outside.chunkData.groundItemList.Single()==ignored && outside.chunkData.groundItemdataList.Single()==ignored.itemData &&
            oldChunk.chunkData.groundItemList.Single()==old && oldChunk.chunkData.groundItemdataList.Single()==old.itemData &&
            Registered(insideChunk,interior),
            "进舱跨区块按车身和房车清单收取，活动列表与区块中的同一实体只收一次");

        Restart(host:true);VehicleState(inside:true);
        wood=Drop();source=RegisterGround(wood);F4();Step(1);
        Check(Untouched() && NetItemSync.releases==0,"联机房主进舱不查询隐藏掉落，不释放网络实体");

        void Skip(string reason,Action<BasicChunk,BasicItem> change)
        {
            Restart();VehicleState(inside:true);
            var item=Drop();var chunk=RegisterGround(item);
            change(chunk,item);
            var entities=chunk.chunkData.groundItemList.ToArray();
            var data=chunk.chunkData.groundItemdataList.ToArray();
            F4();Step(1);
            Check(box.itemList.Count==0 && bag.itemList.Count==0 && gc.removeCalls==0 && item.pickupCalls==0 &&
                chunk.chunkData.groundItemList.SequenceEqual(entities) && chunk.chunkData.groundItemdataList.SequenceEqual(data) &&
                !SystemNotificationPanel.Last.Contains("异常"),"舱内隐藏掉落跳过"+reason);
        }
        Skip("未初始化区块",(c,b)=>c.initCompleted=false);
        Skip("已停用区块",(c,b)=>c.active=false);
        Skip("正在卸载的区块",(c,b)=>c.tearingDown=true);
        Skip("等待停用的区块",(c,b)=>c.awaitingDeactivation=true);
        Skip("尚未就绪的区块",(c,b)=>{c.loading=true;c.ready=false;});
        Skip("实例已被替换的区块",(c,b)=>c.current=false);
        Skip("仅有物品数据、无实体的记录",(c,b)=>c.chunkData.groundItemList.Clear());
        Skip("仅有实体、无物品数据的记录",(c,b)=>c.chunkData.groundItemdataList.Clear());
        Skip("编号相同、数据对象不同的记录",(c,b)=>c.chunkData.groundItemdataList[0]=new(){itemId=b.itemData.itemId});
        Skip("仅父级停用的实体",(c,b)=>b.gameObject.activeSelf=true);
        Skip("标记为 isStandHidden 的实体",(c,b)=>b.isStandHidden=true);
        Skip("不同楼层",(c,b)=>b.itemData.zLevel=1);
        Skip("尚未落地的物品",(c,b)=>b.gameObject.GetComponent<DropEffect>().onGround=false);
        Skip("半径外的同区块物品",(c,b)=>b.transform.position=new(6.1f,0));
        Skip("车尾已满的情况",(c,b)=>box.maxSlots=0);

        Restart();VehicleState(inside:true);
        wood=Drop(n:2);source=RegisterGround(wood);gc.noOp=true;F4();
        Check(gc.removeCalls==1 && box.itemList.Count==0 && bag.itemList.Count==0 && Registered(source,wood) &&
            wood.itemData.itemNumberFloat==2,"区块原生移除无效时撤销车尾新增物品，保留完整来源");

        Restart();VehicleState(inside:true);
        wood=Drop();source=RegisterGround(wood);
        var replacement=new BasicChunk();
        var coord=MapController.TileOf(wood);
        box.afterInsert=()=>MapController.instance.chunks[coord]=replacement;
        F4();
        Check(MapController.instance.chunks[coord]==replacement && Registered(source,wood) &&
            replacement.chunkData.groundItemList.Count==0 && replacement.chunkData.groundItemdataList.Count==0 &&
            gc.removeCalls==0 && box.itemList.Count==0 && bag.itemList.Count==0,
            "入库期间同坐标区块换实例时撤销入库，不移除原区块或新区块物品");
    }
}
