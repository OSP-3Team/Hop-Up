using HopUp.FarmEconomy;

namespace Project.UI
{
    /// <summary>
    /// 농사 행동(수확·심기·물주기) 결과를 안내 문구로 바꿔 화면에 띄운다. (SYS-06·07·15)
    /// 문구를 바꾸고 싶으면 이 파일만 고치면 된다. null이면 아무것도 띄우지 않는다.
    /// </summary>
    public static class FarmNotice
    {
        public static void Harvest(HarvestResult result) => GameNotice.Show(Message(result));
        public static void Plant(PlantResult result) => GameNotice.Show(Message(result));
        public static void Water(WaterResult result) => GameNotice.Show(Message(result));

        public static string Message(HarvestResult result)
        {
            switch (result)
            {
                case HarvestResult.Ok: return "당근을 수확했어요";
                case HarvestResult.InventoryFull: return "인벤토리가 가득 찼어요";
                case HarvestResult.NotReady: return "아직 자라는 중이에요";
                case HarvestResult.PlotLocked: return "아직 열리지 않은 밭이에요";
                default: return null;
            }
        }

        public static string Message(PlantResult result)
        {
            switch (result)
            {
                case PlantResult.Ok: return "씨앗을 심었어요";
                case PlantResult.NoSeed: return "씨앗이 없어요";
                case PlantResult.CropLocked: return "아직 심을 수 없는 씨앗이에요";
                case PlantResult.PlotLocked: return "아직 열리지 않은 밭이에요";
                case PlantResult.UnknownCrop: return "심을 수 없는 아이템이에요";
                default: return null;
            }
        }

        public static string Message(WaterResult result)
        {
            switch (result)
            {
                case WaterResult.Ok: return "물을 줬어요";
                case WaterResult.AlreadyWatered: return "아직 자라는 중이에요";
                case WaterResult.PlotLocked: return "아직 열리지 않은 밭이에요";
                default: return null;
            }
        }
    }
}