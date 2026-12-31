mod { name = "行动值", desc = "/mod av <行动条序号|all> <行动值> 直接改战斗中单位的行动值。" }

command("av", function(player, args)
    if #args < 2 then
        player:message("用法：/mod av <行动条序号|all> <行动值>；0 表示立即行动，只在战斗中有效。")
        return
    end
    player:signal("av", { index = args[1], value = args[2] })
end)
