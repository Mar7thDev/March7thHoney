namespace March7thHoney.GameServer.Server.ClientLua;

/// <summary>
///     Client patches for the photo board (Performance Recall) that the Astral Express room opens. Both replace a
///     stock Lua method; each runs in its own pcall, so a client whose Lua differs keeps its stock board.
/// </summary>
public static class PerformanceRecallLua
{
    public const string Script = """
        pcall(function()
            -- The category tab prefab (ComTab1ATextNoLine) has no UnSelected/TextPanel/TabText or UnSelected/TabIcon,
            -- and the stock _setup_view indexes them unconditionally, which aborts the page with the HUD hidden.
            require("Ui.PerformanceRecall.Widget.PerformanceRecallTypeItemPanel")
            local C = G.PerformanceRecallTypeItemPanel
            function C._setup_view(self)
                local b, row = self._binder, self._category_row
                if b.txt_name_selected ~= nil then b.txt_name_selected:SafeSetTextID(row.Category) end
                if b.txt_name_unselected ~= nil then b.txt_name_unselected:SafeSetTextID(row.Category) end
                if b.img_selected ~= nil then self:_async_load_sprite_to(b.img_selected, row.IconPath) end
                if b.reddot ~= nil then
                    G.RedDotModule.Instance:bind_reddot("PerformanceRecallCategory", self._category_id, self, b.reddot.transform)
                end
            end
        end)
        pcall(function()
            -- PerformanceRecallData also feeds the room's photo wall. Wall-only rows (categories 4000-7000 and about
            -- half of 1000-3000) have no name, image or ImgHeightSize, yet the stock board lists them: nameless tabs
            -- appear and their zero-height cards pile up. Keep only the rows the board can draw.
            require("Ui.PerformanceRecall.Widget.PerformanceRecallContentPanel")
            require("Ui.PerformanceRecall.Widget.PerformanceRecallTypeListPanel")
            local T = CS.RPG.GameCore.PerformanceRecallExcelTable
            local function drawable(ids)
                local out = {}
                for _, id in ipairs(ids) do
                    if T.GetRecallItemHeight(id) > 0 then table.insert(out, id) end
                end
                return out
            end

            local P = G.PerformanceRecallContentPanel
            -- This chunk is resent on every pause; wrap the stock method once, not once per send.
            local refresh = rawget(_G, "__performance_recall_stock_refresh") or P._refresh_subcategory_recalls
            rawset(_G, "__performance_recall_stock_refresh", refresh)
            function P._refresh_subcategory_recalls(self)
                refresh(self)
                self._recalls_ids = drawable(self._recalls_ids)
                local subs = {}
                for _, sub in ipairs(self._subcategory_ids) do
                    local ids = drawable(self._subcategory_to_recall_ids[sub] or {})
                    self._subcategory_to_recall_ids[sub] = ids
                    if #ids > 0 then table.insert(subs, sub) end
                end
                self._subcategory_ids = subs
                self._has_subcategory = #subs > 0
            end

            local L = G.PerformanceRecallTypeListPanel
            function L._init_data(self)
                self._category_ids = {}
                for _, id in ipairs(G.Utils.create_lua_table_from_cs_list(
                        CS.RPG.GameCore.PerformanceRecallCategoryExcelTable.GetAllMainCategory())) do
                    if #drawable(G.Utils.create_lua_table_from_cs_list(T.GetRecallIDsByCategory(id))) > 0 then
                        table.insert(self._category_ids, id)
                    end
                end
                table.sort(self._category_ids, function(a, b) return a < b end)
            end
        end)
        """;
}
